# RememberPassword

RememberPassword adds a **Remember password** checkbox to Valheim's password prompt. Check it when joining a password-protected server. Once the server accepts your connection, the mod saves the password for that server and submits it automatically on future connections.

![Valheim’s Enter Password dialog with an empty password field and the Remember password checkbox beneath it](https://raw.githubusercontent.com/romaindurand/RememberPassword/main/docs/screenshots/password-prompt.png)

If the server reports that the saved password is wrong, the mod forgets it. Join the server again to enter the new password. Other connection errors leave the saved password in place.

## Installation

Install BepInExPack for Valheim and RememberPassword on your Windows client. For a manual installation, place `RememberPassword.dll` in `BepInEx/plugins/RememberPassword/`. The mod runs entirely on the client. A vanilla server can accept connections as usual.

Passwords are encrypted for your Windows user account using Windows Data Protection. The encrypted files are kept in `BepInEx/config/fr.romaindurand.rememberpassword/` in your profile. Delete that directory to forget all saved passwords.
