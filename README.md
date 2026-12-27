# Ascendant's Grip in Hollow Knight

**Notice: This is a BepInEx 5 mod. It is not based on the HK Modding API. Do not confuse the installation methods for the two.**

## Description

After installing this mod, your Mantis Claw will behave as if you had **Ascendant's Grip** from Silksong (works automatically, with no charm needing to be equipped): while on a wall, hold the left/right movement keys to **stick to the wall**, or rapidly tap them to **finely adjust your position** downward.

The SFX of Ascendant's Grip from Silksong has been ported into this mod.

## Things to Know

- The fall speed curve when the character is on a wall but is not holding the left/right movement keys has been changed to that curve in Silksong. Otherwise, the ability to finely adjust position by rapidly tapping these keys could not be reproduced.
- The check for whether Crystal Heart is allowed to be used on walls has been made more lenient. Otherwise, there would be an odd situation where you are sticking to certain narrow walls using Ascendant's Grip but cannot use Crystal Heart.
- The handling of platform edges differs from that in Silksong: in Silksong, from the beginning of the game, the player has the ability to automatically climb onto a platform when jumping to its edge, even before obtaining Cling Grip. Hollow Knight, however, has never had this ability. Since using wall-sticking at platform edges looks very strange and there is no auto-climb ability, this mod chooses to let the player first fall to a non-edge position before Ascendant's Grip can stick to the wall.

## Build

### Visual Studio 2022

1. Open **HK_AscendantsGrip.csproj**.
2. Select **Release** and **Any CPU**, then build the project.
3. The output is **bin\Release\HK_AscendantsGrip.dll**.

The project targets .NET Framework 4.8 (x64). It does not need the .NET SDK; do not use dotnet build. **Directory.Build.props** in the repository root defaults the game path to **D:\Steam\steamapps\common\Hollow Knight**; change **HKRoot** in it if the game is installed elsewhere.

### Command line

You can also build directly with MSBuild. **HKRoot** can be overridden on the command line:

```powershell
& 'D:\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe' `
  '.\HK_AscendantsGrip.csproj' `
  /p:Configuration=Release `
  /p:HKRoot='D:\Steam\steamapps\common\Hollow Knight'
```

The output is also **bin\Release\HK_AscendantsGrip.dll**.

The game DLLs and **BepInEx** DLLs referenced by the project all use Private=false and are not shipped with the plugin.
