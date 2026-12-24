# IdleConstructionWealth (AuroraPatch mod)

**Targets Aurora C# 3.3.1.** (Structurally verifies the colony increment update and periodic wealth routine via IL checks at startup; refuses to apply if obfuscated names or call counts shift in a future Aurora build.)

Converts **unallocated construction capacity** into **racial wealth** (default **1.0 wealth per idle build point**) and records it on the Wealth screen under its own income category, **Excess Factory Production**:

| Setting / Behavior | Default | Effect |
|---|---|---|
| **Conversion Rate** (`WealthPerIdleBP`) | `1.0m` | Wealth earned per idle construction build point |
| **Minimum Idle Share** (`MinIdlePercent`) | `0m` | Ignores colonies with less than this % of construction capacity idle (`0` = pay for any idle capacity) |
| **Annual Cap per Colony** (`MaxWealthPerYearPerColony`) | `0m` | Optional yearly wealth ceiling per colony (`0` = no ceiling) |
| **Wealth Ledger Category** | ID `5400` (`Excess Factory Production`) | Displayed right after *Worker Taxes* (`2.0`) and *Financial Centres* (`2.5`) at `DisplayOrder = 2.6` |
| **Ordnance / Fighter Factories** | Not counted | Only `AuroraProductionCategory.Construction` projects/capacity are checked |

> [!CAUTION]
> **Do not report bugs on a modded save file.** Never submit bug reports to the Aurora developer using a save file created or played with this (or any other) mod installed.

## What problem it solves

In vanilla Aurora, any construction factory capacity not assigned to an active project simply sits idle and produces nothing. This mod converts that unused capacity into wealth paid immediately each increment and itemized monthly on the Wealth screen, rewarding spare industrial capacity without altering active construction projects.

## Install

1. Ensure **AuroraPatch** is already installed in your Aurora folder (providing `AuroraPatch.exe` and `0Harmony.dll`).
2. **Back up `AuroraDB.db`** before installing, as this mod registers the `Excess Factory Production` income category (ID `5400`) in `DIM_WealthUse`.
3. Download the release `.zip` and extract it into `<Aurora>\Patches\` so that `IdleConstructionWealth.dll` sits inside `<Aurora>\Patches\IdleConstructionWealth\`.
4. Launch Aurora via `AuroraPatch.exe` and check `AuroraPatch.log` for:
   ```text
   [IdleConstructionWealth] Wealth category 'Excess Factory Production' (ID 5400) ready.
   [IdleConstructionWealth] Active. 1 wealth per idle construction BP. Counting ordnance/fighter factories: no. Minimum idle share to pay out: 0%.
## Building from source

If you prefer to compile the mod yourself:

1. Ensure the **.NET Framework 4.8 targeting pack** and **.NET SDK** are installed.
2. Clone or download this repository, open a terminal in the project folder, and run:
   ```powershell
   dotnet build -c Release -p:AuroraRoot="C:\Path\To\Aurora"
