const jobs = new Map();

async function badge(tabId, text, color, title) {
  try {
    await Promise.all([
      chrome.action.setBadgeText({tabId, text}),
      chrome.action.setBadgeBackgroundColor({tabId, color}),
      chrome.action.setTitle({tabId, title})
    ]);
  } catch {
    // The tab can close while its download finishes.
  }
}

function downloadTab(tab) {
  if (jobs.has(tab.id)) return;
  let page;
  try { page = new URL(tab.url); } catch { /* New or restricted tab. */ }
  if (!page || !["https:", "http:"].includes(page.protocol) ||
      !["youtu.be", "youtube.com", "www.youtube.com", "music.youtube.com", "m.youtube.com"].includes(page.hostname)) {
    return badge(tab.id, "!", "#a73535", "Önce bir YouTube videosu aç.");
  }
  const port = chrome.runtime.connectNative("com.cancka.downloader");
  jobs.set(tab.id, port);
  badge(tab.id, "↓", "#245886", "İndiriliyor…");
  let answered = false;
  port.onMessage.addListener(result => {
    answered = true;
    if (result.ok) badge(tab.id, "✓", "#195b46", "İndirilenler · " + result.name);
    else badge(tab.id, "!", "#a73535", result.error);
    port.disconnect();
    jobs.delete(tab.id);
    if (result.version && result.version !== chrome.runtime.getManifest().version) chrome.runtime.reload();
  });
  port.onDisconnect.addListener(() => {
    const reason = chrome.runtime.lastError?.message;
    if (!answered) badge(tab.id, "!", "#a73535", "Windows uygulamasına ulaşılamadı. " + (reason || ""));
    if (jobs.get(tab.id) === port) jobs.delete(tab.id);
  });
  port.postMessage({url: page.href});
}

chrome.action.onClicked.addListener(downloadTab);

chrome.runtime.onInstalled.addListener(() => {
  chrome.runtime.sendNativeMessage("com.cancka.downloader", {action: "installed"}).catch(() => {});
  chrome.contextMenus.removeAll(() => {
    chrome.contextMenus.create({id: "audio", title: "İndirme biçimini Ses yap", contexts: ["action"]});
    chrome.contextMenus.create({id: "video", title: "İndirme biçimini Video + ses yap", contexts: ["action"]});
    chrome.contextMenus.create({id: "open", title: "Uygulama ve güncellemeler", contexts: ["action"]});
  });
});
chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  if (!["audio", "video", "open"].includes(info.menuItemId)) return;
  try {
    const req = info.menuItemId === "open" ? {action:"open"} : {action:"mode",mode:info.menuItemId};
    const reply = await chrome.runtime.sendNativeMessage("com.cancka.downloader", req);
    if (!reply.ok) throw Error(reply.error);
    if (info.menuItemId === "open") return;
    const mode = reply.mode === "video" ? "Video + ses" : "Ses";
    await badge(tab.id, "", "#195b46", mode + " seçildi · İndirmek için tıkla");
  } catch (e) { await badge(tab.id, "!", "#a73535", e.message); }
});
