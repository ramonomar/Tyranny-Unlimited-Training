# Unlimited Training

## Description

Unlimited Training removes the per-level limit on skill training in **Tyranny**. The Fatebinder and companions can keep training even if they have already used all their training sessions in an existing save.

Trainers still charge the usual price and teach only the skills they offer, up to their normal rank limits. The game awards experience as usual.

The BepInEx plugin ID and HarmonyX patch owner are both `tyranny.unlimitedtraining`.

## Compatibility

Unlimited Training does not check the game version or storefront. It makes no calls to Steamworks or GOG Galaxy.

| Edition | Test status |
| --- | --- |
| Steam on 64-bit Windows | Confirmed working with Tyranny `1.2.1.160`. |
| GOG | **Not yet tested.** |
| Other game versions or storefronts | Untested. |

Even if two editions report the same version number, their game code may differ. BepInEx must be able to load the plugin, and the training methods in `Assembly-CSharp.dll` must match the instruction patterns that the HarmonyX patches expect.

## Requirements

### To play

- **Tyranny** for 64-bit Windows.
- **BepInEx 5** for 64-bit Windows with HarmonyX. The mod was tested with BepInEx 5.4.23.6 and HarmonyX 2.9.0.0.

### To build or run tests

- A local installation of the game with BepInEx and HarmonyX.
- The **.NET SDK**. The project was built with SDK 10.0.116 and targets .NET Framework 3.5 (`net35`) for compatibility with Tyranny's Mono runtime.
- The automated tests also use PowerShell and the 64-bit .NET Framework 4 C# compiler included with Windows.

## Installation

1. Download `UnlimitedTraining-1.0.0.zip` from the GitHub release assets and close Tyranny.
2. Open the game folder containing `Tyranny.exe`.
3. Extract `UnlimitedTraining-1.0.0.zip` into that folder. The archive contains only the plugin DLL, with the folder structure already in place.
4. Check that the file is at `BepInEx\plugins\UnlimitedTraining\UnlimitedTraining.dll`. Keep only one copy of the DLL under `BepInEx\plugins`.
5. Launch the game and visit a skill trainer.

The training screen uses the game's language. In English, the counter reads `Ranks trainable this level: No Limit`. Even if a character has no sessions left, the training button stays available as long as you can afford the next rank and the trainer can teach it.

To verify that the plugin loaded, look for this message in `BepInEx\LogOutput.log`.

```text
Unlimited skill training is active. Costs and trainer limits are unchanged.
```

## Uninstallation

1. Close Tyranny.
2. Delete `BepInEx\plugins\UnlimitedTraining\UnlimitedTraining.dll`.
3. Launch the game again to restore the original training limit.

Each character starts with five training sessions and gains five more per level through normal progression. Unused sessions carry over. While the mod is active, training leaves that balance untouched and level-ups still add sessions.

After you remove the mod, the game uses each character's saved balance again. Money spent and experience earned while the mod was active remain part of your save.

## Compilation

Open PowerShell in the folder containing [UnlimitedTraining.csproj](UnlimitedTraining.csproj). The project reads the game assemblies from `Data\Managed` and the BepInEx and HarmonyX assemblies from `BepInEx\core`.

By default, the build looks for Tyranny in Steam's library under Program Files (x86). The installed plugin does not use this path. Run the command for the output you want.

```powershell
# Build the plugin at bin\Release\net35\UnlimitedTraining.dll
dotnet build -c Release

# Build the plugin and create dist\UnlimitedTraining-1.0.0.zip
dotnet build -c Release -t:Package
```

If Tyranny is installed elsewhere, pass the folder containing `Tyranny.exe` as `GameDir`.

```powershell
$gameDir = Read-Host "Path to the folder containing Tyranny.exe"
dotnet build -c Release -t:Package "-p:GameDir=$gameDir"
```

To save the path for both builds and tests, create `Directory.Build.local.props` next to the project file and replace the placeholder below. Git ignores this file.

```xml
<Project>
  <PropertyGroup>
    <GameDir>PATH_TO_TYRANNY</GameDir>
  </PropertyGroup>
</Project>
```

Building and testing leave the installed plugin unchanged. To use a new build, close the game and replace the installed DLL with the one from `bin\Release\net35`. The release ZIP contains only the plugin. Game files, BepInEx, HarmonyX and local settings stay on your machine.

### Running the tests

The [test script](tests/Run.ps1) builds the plugin and runs the tests in a separate process using Tyranny's 64-bit Mono runtime. Choose the command that matches your installation.

```powershell
# Use the project settings
.\tests\Run.ps1

# Use the game folder entered above
.\tests\Run.ps1 -GameDir $gameDir
```

The tests run the game's training methods with simulated scene objects and game services. They check the original limit at zero sessions, eight purchases at the same level, preservation of the saved balance, prices, XP, insufficient funds, exact payment, trainer rank limits, and removal of the patches. To check the rendered interface and gameplay, visit a trainer in the game.

## How it works

The [plugin](Plugin.cs) applies three [HarmonyX patches](TrainingPatches.cs) in memory. The original `Assembly-CSharp.dll` stays intact.

| Game method | What the patch changes |
| --- | --- |
| `UISkillTrainingUpgrade.LoadSkill` | Keeps the training button available when the character has no sessions left, subject to the usual price and rank checks. |
| `UISkillTrainingManager.OnTrainButtonClicked` | Skips the session check and the deduction of one session. The game still charges the player and awards XP. |
| `UISkillTrainingManager.LoadSelectedCharacterInformation` | Replaces the number of remaining sessions with the game's localized “No Limit” text (ID `3330`) and keeps the original label format (ID `4458`). |

The property `Game.CharacterStats.PossibleSkillTrainings` reads and writes the persistent field `m_numSkillTrainingsAvailable`. The plugin leaves both the property and `LevelUpTo` unchanged. If HarmonyX cannot find the expected instructions, the plugin logs the error and attempts to remove its own patches.
