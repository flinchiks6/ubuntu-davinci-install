<div align="center">

# Ubuntu Davinci Installer

**A desktop installer for Ubuntu on Xiaomi Mi 9T (davinci).**

Built with C# and Avalonia UI for Windows and Linux.

[![Build](https://github.com/flinchiks6/ubuntu-davinci-test/actions/workflows/build.yml/badge.svg)](https://github.com/flinchiks6/ubuntu-davinci-test/actions/workflows/build.yml)
[![Platform](https://img.shields.io/badge/platform-Windows%20%7C%20Linux-64748b)](#)
[![.NET](https://img.shields.io/badge/.NET-8-512bd4)](https://dotnet.microsoft.com/)
[![UI](https://img.shields.io/badge/UI-Avalonia-8b5cf6)](https://avaloniaui.net/)

</div>

---

## Overview

Ubuntu Davinci Installer is a cross-platform desktop application intended to make installing the Ubuntu Davinci firmware more straightforward. It guides the user through selecting a firmware archive, validating its contents, checking a connected Fastboot device, and carrying out the installation.

**Target device:** Xiaomi Mi 9T  
**Device codename:** `davinci`

> [!WARNING]
> This project is under active development and is **not yet recommended for general/public use**. The installer writes directly to device partitions. A mistake, incompatible firmware archive, cable interruption, or unexpected device state can make the phone unbootable or cause data loss. Use it only if you understand the risks and can recover your device.

## Download

**You do not need to install .NET, compile the source code, or download Android Platform Tools separately.**

Open the [Releases page](https://github.com/flinchiks6/ubuntu-davinci-test/releases/latest) and download the package for your computer:

| Platform | Release asset |
|---|---|
| Windows 10/11 x64 | `UbuntuDavinciInstaller-win-x64.zip` |
| Linux x64 | `UbuntuDavinciInstaller-linux-x64.zip` |

Extract the ZIP archive and launch the application. Android Platform Tools, including Fastboot, are bundled with each package.

## Download the Ubuntu firmware

The firmware is published separately from the installer.

1. Open the [Ubuntu-Davinci firmware Releases](https://github.com/flinchiks6/Ubuntu-Davinci/releases/latest).
2. Download the firmware ZIP attached to the latest release. Do not download GitHub's automatically generated source-code archives.
3. Keep the firmware ZIP somewhere accessible; you will select it inside Ubuntu Davinci Installer.

Use only a release explicitly published for **Xiaomi Mi 9T (`davinci`)**. Do not use development artifacts from GitHub Actions or firmware intended for another device.

> [!IMPORTANT]
> You need **two separate downloads**: the installer package from this repository, and the Ubuntu firmware ZIP from [Ubuntu-Davinci Releases](https://github.com/flinchiks6/Ubuntu-Davinci/releases/latest).

> [!NOTE]
> If the Releases page does not contain a published version yet, the first downloadable release has not been published. Wait for an official release rather than using development artifacts.

## Current capabilities

- Windows and Linux desktop builds.
- Avalonia interface with light/dark theme support.
- Firmware ZIP inspection and required-image validation.
- SHA-256 verification before installation and after extraction.
- Fastboot device detection and target-device checks.
- Fixed, allow-listed flashing plan; archive-provided scripts are not executed.
- Installation stops when a flashing command fails.
- Installation logs for troubleshooting.

Features and platform behaviour are still being tested. A successful application build does not by itself mean that flashing has been validated on every device or firmware revision.

## Known firmware issues

The current Ubuntu Davinci device build has several known issues that are important to be aware of after installation:

- **Bluetooth:** turning Bluetooth off may cause the system to crash.
- **Brightness:** rapidly changing brightness may produce graphical artifacts.
- **Display:** turning the screen off may leave the system unresponsive; a forced reboot may be required to recover.

The display issue is particularly disruptive. Until it is fixed, avoid turning the screen off while using the current firmware build. These are firmware limitations, not installer errors.

- **USB OTG:** an OTG device is detected only if it is connected before the system/kernel initializes. Connecting an OTG device after Ubuntu has fully booted currently produces no response. This is a firmware/kernel limitation, not an installer defect.

## Firmware archive

The installer expects a ZIP archive containing these image files and a checksum manifest:

| File | Purpose | Target partition |
|---|---|---|
| `uboot.img` | U-Boot image | `boot` |
| `esp.img` | EFI System Partition image | `cache` |
| `rootfs.img` | Ubuntu root filesystem | `userdata` |
| `SHA256SUMS` | SHA-256 checksums | — |

The partition mapping follows the Ubuntu-Davinci flashing layout. Do not use archives intended for another device or a different partition layout.

The installer does not execute scripts supplied inside the firmware ZIP. The archive is treated as data; the application uses its own predefined flashing operations.

## Requirements

- A Xiaomi Mi 9T (`davinci`).
- An unlocked bootloader.
- A working USB data cable and a direct USB connection where possible.
- The phone booted into Fastboot mode.
- A compatible Ubuntu Davinci firmware ZIP.
- Windows x64 or Linux x64.

## Installation workflow

1. Back up anything important from the phone. Installation can erase user data.
2. Download the installer for your operating system from this repository's [Releases](https://github.com/flinchiks6/ubuntu-davinci-test/releases/latest).
3. Download the Ubuntu firmware ZIP from the separate [Ubuntu-Davinci Releases](https://github.com/flinchiks6/Ubuntu-Davinci/releases/latest) page. Choose a release for Xiaomi Mi 9T (`davinci`).
4. Extract the installer package and launch the application.
5. Boot the Xiaomi Mi 9T into Fastboot mode and connect it to the computer.
6. In the installer, select the firmware ZIP downloaded in step 3.
7. Wait for archive and SHA-256 validation to complete.
8. Confirm that the detected device is `davinci`.
9. Review the listed operations and data-loss warning.
10. Start installation only when all checks pass. Do not disconnect the cable or power off the phone while a flash operation is running.

If a command fails, the installer stops. Do not assume that the installation completed; save the log and resolve the reported error before attempting another flash.

## Build from source

Building is intended for developers. Regular users should use the prebuilt packages in [Releases](https://github.com/flinchiks6/ubuntu-davinci-test/releases/latest).

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then run:

```bash
git clone https://github.com/flinchiks6/ubuntu-davinci-test.git
cd ubuntu-davinci-test
dotnet restore
dotnet run
```

To publish a local build:

**Windows x64**
```powershell
dotnet publish UbuntuDavinciInstaller.csproj -c Release -r win-x64 --self-contained true
```

**Linux x64**
```bash
dotnet publish UbuntuDavinciInstaller.csproj -c Release -r linux-x64 --self-contained true
```

## Development

- **Language:** C#
- **Framework:** .NET 8
- **UI:** Avalonia 11
- **Architecture:** MVVM
- **CI:** GitHub Actions

Contributions, bug reports, and tested compatibility reports are welcome. When reporting an issue, include your operating system, installer version, firmware archive version, Fastboot version, and the relevant application log. **Never include passwords, access tokens, or other secrets.**

## Disclaimer

This is an independent community project. It is not affiliated with, endorsed by, or supported by Xiaomi, Canonical, or the Ubuntu project. Ubuntu and Xiaomi are trademarks of their respective owners.

Use this software at your own risk. Always verify that the firmware archive is intended for your exact device before proceeding.
