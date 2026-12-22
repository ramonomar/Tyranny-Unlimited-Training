# Unlimited Training

Unlimited Training removes the per-level skill training limit for the Fatebinder and companions in **Tyranny**. Trainers still charge their usual prices and teach only the skills they offer, up to their normal rank limits. You earn skill XP as usual.

## Existing saves

Characters in existing saves can train even if they have no sessions left.

Each character starts with five sessions and gains five more per level. Unused sessions carry over. While the plugin is active, training no longer reduces that balance.

## Requirements

| Component | Tested version |
| --- | --- |
| Tyranny for 64-bit Windows | `1.2.1.160` (Steam) |
| BepInEx 5 for Unity Mono (Windows x64) | `5.4.23.6` |
| HarmonyX (included with BepInEx) | `2.9.0.0` |

The plugin uses the game's runtime and the copy of HarmonyX in `BepInEx\core\0Harmony.dll`. You need the .NET SDK only to [build from source](#build-from-source).

## Compatibility

Testing covered only the Steam build listed above. **The GOG edition is untested.**

The plugin does not check the game version or storefront. It makes no calls to Steamworks or GOG Galaxy.

Even editions with the same version number can have different game code. BepInEx must be able to load the plugin, and the training methods in `Assembly-CSharp.dll` must match the [expected instruction patterns](#how-it-works).

## Installation

1. Close Tyranny and open the folder containing `Tyranny.exe`.
2. If you haven't installed BepInEx 5 yet, extract [`BepInEx_win_x64_5.4.23.6.zip`](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip) into the game folder, launch Tyranny once, and close it.
3. Download [`UnlimitedTraining-1.0.0.zip`](https://github.com/ramonomar/Tyranny-Unlimited-Training/releases/download/v1.0.0/UnlimitedTraining-1.0.0.zip) and extract it into the game folder. Replace the old DLL if prompted.
4. Check that the DLL is at `BepInEx\plugins\UnlimitedTraining\UnlimitedTraining.dll`. Keep only one copy of this DLL under `BepInEx\plugins`.
5. Launch Tyranny and [verify the installation](#verify-the-installation).

The ZIP contains only the plugin DLL in its installation folder. Leave the game assemblies and BepInEx core files in place. No configuration is required.

### Verify the installation

Open `BepInEx\LogOutput.log` after launching Tyranny. Look for this message from `Unlimited Training`.

```text
Unlimited skill training is active. Costs and trainer limits are unchanged.
```

Visit a skill trainer. In English, the counter reads `Ranks trainable this level: No Limit`. Other languages use the game's own translation. The training button stays available as long as you can afford the next rank and the trainer can teach it.

If the log has no entries for the plugin, check that BepInEx loaded and that the DLL is under `BepInEx\plugins`.

## Uninstallation

1. Close Tyranny.
2. Delete `BepInEx\plugins\UnlimitedTraining\UnlimitedTraining.dll`. Leave BepInEx and your other plugins in place.
3. Launch Tyranny again.

Tyranny resumes counting training sessions from each character's saved balance. Removing the plugin does not refund money or take away earned XP.

## Build from source

Use a local installation of Tyranny with BepInEx 5 on Windows. The project targets .NET Framework 3.5 (`net35`) and was built with .NET SDK `10.0.116`. The first build may need NuGet access to restore the .NET Framework 3.5 reference assemblies.

Open PowerShell in the repository root. By default, the build looks for Tyranny in Steam's library under `Program Files (x86)`. The installed plugin does not use this path.

The [project](UnlimitedTraining.csproj) reads game assemblies from `Data\Managed` and loads BepInEx and HarmonyX from `BepInEx\core`. Choose the command for the output you want.

```powershell
# Build the plugin
dotnet build -c Release

# Build the plugin and create dist\UnlimitedTraining-1.0.0.zip
dotnet build -c Release -t:Package
```

If Tyranny is installed elsewhere, pass the folder containing `Tyranny.exe` as `GameDir`.

```powershell
$gameDir = Read-Host 'Path to the folder containing Tyranny.exe'
dotnet build -c Release -t:Package "-p:GameDir=$gameDir"
```

To save the path for both builds and tests, create `Directory.Build.local.props` in the repository root and replace `PATH_TO_TYRANNY` with your game folder. Git ignores this file.

```xml
<Project>
  <PropertyGroup>
    <GameDir>PATH_TO_TYRANNY</GameDir>
  </PropertyGroup>
</Project>
```

The build produces `bin\Release\net35\UnlimitedTraining.dll`. Building and testing leave the game folder unchanged.

To install your build, close Tyranny and copy the DLL to `BepInEx\plugins\UnlimitedTraining\`. Create the folder if needed.

### Running the tests

The [test script](tests/Run.ps1) builds the plugin and runs the tests in a separate process using Tyranny's 64-bit Mono runtime. It also uses the 64-bit .NET Framework 4 C# compiler included with Windows. Choose the command that matches your installation.

```powershell
# Use the project settings
.\tests\Run.ps1

# Use the game folder entered above
.\tests\Run.ps1 -GameDir $gameDir
```

The tests run the game's training methods with simulated scene objects and game services. They check the original limit at zero sessions, then buy eight ranks at the same level without changing the saved balance. They also cover prices, XP, insufficient funds, exact payment, trainer rank limits, and patch removal. To check the in-game interface, [visit a trainer](#verify-the-installation).

## How it works

The [plugin](Plugin.cs) patches `Assembly-CSharp.dll` in memory. The file on disk stays intact. The BepInEx plugin ID and HarmonyX patch owner are both `tyranny.unlimitedtraining`.

[Three HarmonyX patches](TrainingPatches.cs) change how the training screen checks and displays the number of remaining sessions.

| Game method | What the patch changes |
| --- | --- |
| `UISkillTrainingUpgrade.LoadSkill` | Keeps the training button available when the character has no sessions left, subject to the usual price and rank checks. |
| `UISkillTrainingManager.OnTrainButtonClicked` | Skips the session check and the deduction of one session. The game still charges the player and awards XP. |
| `UISkillTrainingManager.LoadSelectedCharacterInformation` | Replaces the number of remaining sessions with the game's localized “No Limit” text (ID `3330`) and keeps the original label format (ID `4458`). |

The property `Game.CharacterStats.PossibleSkillTrainings` reads and writes the persistent field `m_numSkillTrainingsAvailable`. The plugin leaves both the property and `LevelUpTo` unchanged. If HarmonyX cannot find the expected instructions, the plugin logs the error and attempts to remove its own patches.
