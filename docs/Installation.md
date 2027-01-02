# Installing OpenModbus

[Português](Instalação.md)

Download the package of your system from the [releases](https://github.com/MarcosPaul0/open-modbus/releases). Only x64 computers are supported. You do not need .NET.

## Check the file

The packages are not signed. Compare the SHA-256 sum of the file with the one in `SHA256SUMS.txt`, on the same page:

- Windows, in PowerShell: `Get-FileHash .\OpenModbus-1.0.0-x64-setup.exe`
- Linux: `sha256sum --check --ignore-missing SHA256SUMS.txt`

## Windows 10 and 11

1. Open `OpenModbus-1.0.0-x64-setup.exe`. It installs for your user only and does not ask for an administrator.
2. Windows shows "Windows protected your PC", because the program is not signed. If the sum is right, click **More info** and then **Run anyway**.

To remove it, use the list of installed applications in the settings of Windows.

## Debian, Ubuntu and derivatives

```bash
sudo apt install ./openmodbus_1.0.0_amd64.deb
```

To remove it: `sudo apt remove openmodbus`.

## Other Linux distributions

```bash
chmod +x OpenModbus-1.0.0-x86_64.AppImage
./OpenModbus-1.0.0-x86_64.AppImage
```

To remove it, turn off "Start with the system" in the settings and delete the file. If you move or rename the file, turn "Start with the system" off and on again.

## Serial port on Linux

Modbus RTU needs access to the serial port. Add your user to the group that owns it, then end the session and start it again:

- Debian, Ubuntu and Fedora: `sudo usermod -aG dialout $USER`
- Arch and Manjaro: `sudo usermod -aG uucp $USER`

## Update

Exit OpenModbus, in its window or in its tray icon, and install the new version over the old one. Your connections, variables and alerts stay.

The name of an AppImage has its version: after an update, turn "Start with the system" off and on again.

They also stay when you remove OpenModbus. To delete them too, delete the folder `%APPDATA%\OpenModbus` on Windows or `~/.config/OpenModbus` on Linux.
