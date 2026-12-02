# Code signing policy

Can Çiftçi ([canciftci](https://github.com/canciftci)) maintains the source, reviews contributions and approves production releases. Windows releases are built from the public repository. The project is applying for free code signing by SignPath.io using a SignPath Foundation certificate. Approval is pending. For a signed release, the Windows installer and the CANCKA programs inside it must have valid timestamped signatures before publication.

## Privacy

CANCKA reads the active YouTube address locally to display its download button. Clipboard monitoring is optional and disabled by default. Starting a download sends the selected media request to YouTube and its media servers through yt-dlp. Setup downloads missing components from GitHub. Automatic update checks contact GitHub at startup and periodically while enabled. Preferences are stored on the computer. CANCKA has no analytics or account service. [Google privacy policy](https://policies.google.com/privacy) · [GitHub privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)

## Release configuration

After admission, configure the approved project, production policy and GitHub repository in SignPath. Import the three XML files under `signing/` using their filenames without the extension as slugs. Limit the production policy to this repository, the main branch and its Windows release workflow. Keep production approval with the maintainer.

In GitHub Actions, set the secret `SIGNPATH_API_TOKEN` to a submission-only token. Set the variables `SIGNPATH_PROJECT_SLUG`, `SIGNPATH_POLICY_SLUG` and `SIGNPATH_PUBLISHER_SUBJECT` from the approved configuration. Set `SIGNPATH_ORGANIZATION_ID` last and run the Windows release workflow from main to sign the pending version. Subsequent version increases on main start signing automatically. The programs and maintenance helper must be signed before packaging the uninstaller, followed by the outer installer. Each step submits a request under the same policy.

The updater checks the release digest, product version, timestamp and Windows publisher identity using WinVerifyTrust and X509Certificate APIs (no PowerShell). Certificate renewal under the same subject does not require a client update. If the publisher identity changes, arrange a transition release with the previous identity before switching.

The public 1.2.7 installer is unsigned. Its updater accepts a newer installer from this repository only after checking its release digest, product, version, trusted timestamped Authenticode signature and SignPath Foundation publisher name. Use a new tag for the first signed release (planned v1.2.8) so 1.2.7 clients see the update. From 1.2.8 onward, clients prompt before installing an update and restart through `/update` without a manual installer step.
