# Ubuntu Davinci Installer

Avalonia UI (.NET 8, MVVM) installer that flashes an Ubuntu firmware ZIP to a Xiaomi Mi 9T (`davinci`) via Fastboot.

Build: `dotnet run` or push to GitHub — Actions publish `win-x64` and `linux-x64` artifacts with Platform Tools bundled.

## Before you ship — read this
- `Services/InstallerService.cs` → `FlashPlan.Default` is an **assumption** (uboot.img→boot, esp.img→esp, rootfs.img→userdata). Verify against the real firmware docs.
- `AppInfo.Repository` (Services/SettingsService.cs): set `owner/repo` to enable update checks.
- Not compiled/tested by the author's tooling; first CI run may need small fixes.

## Safety design
Fastboot is only run after archive verification; product must equal `davinci` and bootloader must not be locked; device is re-checked right before flashing; only the three whitelisted images are flashed to whitelisted partitions (deny-list for critical partitions); archive scripts are never executed; Zip Slip paths are rejected and images are extracted under fixed names with SHA256 re-verified; installation stops on the first failed command; fastboot is never killed mid-flash (cancel works between steps).
