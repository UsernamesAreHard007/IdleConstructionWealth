# TerraformCapFix (AuroraPatch mod)

**Targets Aurora C# 3.3.1.** (Port of the 2.7.1 mod. Avoids hard-coded obfuscated names altogether—it discovers the terraforming step method and every required field dynamically via IL scanning and fails closed if anything does not match.)

Makes terraformers stop adding or removing a gas **exactly** at the level set on the colony's **Environment** tab, instead of overshooting it when terraforming capacity is high:

| Situation | Vanilla Behavior | With TerraformCapFix |
|---|---|---|
| **Adding** a gas, level set | Applies the colony's *full* output before checking the limit, which can overshoot into dangerous levels on small bodies | **Adds only what is left before the level**; stops right on it |
| **Removing** a gas, level set | Removes the *full* output in one step and can wipe the gas out entirely | **Removes only down to the level**; never goes below it |
| **No level set** (`0`, "remove everything") | Unchanged | **Unchanged** |

Terraforming rates, costs, and completion messages stay completely vanilla—this only trims the final increment so it lands on your target.

> [!CAUTION]
> **Do not report bugs on a modded save file.** Never submit bug reports to the Aurora developer using a save file created or played with this (or any other) mod installed.

## What problem it solves

Terraforming output scales with the number of terraformers and the size of the body. On small moons or planets with heavy terraforming capacity, a single increment can exceed the entire gap between the current atmosphere and your target. Because vanilla checks the limit *after* applying the full amount, your Environment-tab setting acts as "stop once you're past this" rather than "stop here." This mod clamps the final step so it stops exactly where you asked.

## Install

1. Ensure **AuroraPatch** is already installed in your Aurora folder (providing `AuroraPatch.exe` and `0Harmony.dll`).
2. Download the release `.zip` and extract it into `<Aurora>\Patches\` so that `TerraformCapFix.dll` sits inside `<Aurora>\Patches\TerraformCapFix\`.
3. Launch Aurora via `AuroraPatch.exe` and check `AuroraPatch.log` for:
   ```text
   [TerraformCapFix] Active on ... Terraformers now stop adding or removing a gas exactly at the Environment-tab level.

## Building from source

If you prefer to compile the mod yourself:

1. Ensure the **.NET Framework 4.8 targeting pack** and **.NET SDK** are installed.
2. Clone or download this repository, open a terminal in the project folder, and run:
   ```powershell
   dotnet build -c Release -p:AuroraRoot="C:\Path\To\Aurora"