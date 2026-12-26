# Artifact of Coexistence

[![Thunderstore](https://img.shields.io/thunderstore/v/BlastFurnace1290/VoidCoexistence?style=for-the-badge&logo=thunderstore&logoColor=white&label=Thunderstore&color=23ffb0)](https://thunderstore.io/c/riskofrain2/p/BlastFurnace1290/VoidCoexistence/)
[![GitHub Release](https://img.shields.io/github/v/release/BlastFurnace1290/ArtifactOfCoexistence?style=for-the-badge&logo=github&label=GitHub%20Release)](https://github.com/BlastFurnace1290/ArtifactOfCoexistence/releases/latest)

> **Download:** [Thunderstore (`BlastFurnace1290/VoidCoexistence`)](https://thunderstore.io/c/riskofrain2/p/BlastFurnace1290/VoidCoexistence/) · [GitHub Releases](https://github.com/BlastFurnace1290/ArtifactOfCoexistence/releases/latest)
> - **Recommended (r2modman / Thunderstore Mod Manager):** Install directly from [Thunderstore](https://thunderstore.io/c/riskofrain2/p/BlastFurnace1290/VoidCoexistence/).
> - **Manual BepInEx install:** Download `BlastFurnace1290-VoidCoexistence-x.y.z-ManualInstall.zip` from [GitHub Releases](https://github.com/BlastFurnace1290/ArtifactOfCoexistence/releases/latest) and extract its folder into `BepInEx/plugins/`.

A Risk of Rain 2 mod that adds the **Artifact of Coexistence** — when enabled, void items no longer corrupt their uncorrupted counterparts, letting both function side-by-side in your inventory (for example, holding **Polylute** and **Ukulele** at the same time).

## Features

- **Artifact of Coexistence**: Toggleable in the lobby like any vanilla artifact. When disabled, the game behaves 100% vanilla.
- **Per-Item RiskOfOptions Toggles**: Automatically discovers every registered void item at game load — including vanilla items, all 27 **Nautilus** void items, and any other mod using standard `ContagiousItem` relationships — and creates live checkboxes grouped by tier, plus **Enable All** / **Disable All** buttons.
- **Pickup Notification Fix**: Restores standard pickup banners when picking up an uncorrupted item while already holding its void counterpart.
- **Full Mod Compatibility**:
  - **Nautilus** (`hex3`): Automatically discovers all 27 Nautilus void items (including multi-target items like *Crabsinthe*, *Pale Star*, and *Drenched Perforator*) and hooks *Rebirth*'s active corruption so it obeys your active-corruption policy and per-item toggles.
  - **Quality** (`Goorakh` / `com.Gorakh.ItemQualities`): Soft-bridges `QualityCatalog` so Uncommon/Rare/Epic/Legendary variants are grouped cleanly under a single base toggle (no 5× duplicate checkboxes), preserves every Quality IL hook anchor, keeps Quality void-item tier upgrades intact, and respects Quality variants in corner-case checks (e.g. Quality Pluripotent Larva).
  - **Starstorm 2** (`TeamMoonstorm`): Cleanly compatible with Starstorm 2 installed in your modpack.

---

## Corner-Case Audit & Configurable Fixes

All 14 vanilla void item pairs were audited at the decompiled RoR2 code level. Four pairs have real conflicts or priority decisions when coexisting — all four are fixed and configurable live in **RiskOfOptions → Artifact of Coexistence → 2. Corner Cases**:

| Pair | Vanilla Behavior When Coexisting | Artifact of Coexistence Fix & Options |
|---|---|---|
| **AtG Missile Mk. 1 ↔ Plasma Shrimp** | Vanilla uses `if (Missile > 0) ... else { MissileVoid }` — holding a single AtG completely disables Plasma Shrimp even when AtG fails its 10% roll. | **BothFire** *(default)*: Both evaluate independently.<br>**AtGOnly**: Vanilla `else` suppression.<br>**PlasmaShrimpOnlyWhileShielded**: Plasma Shrimp takes priority while shielded; AtG rolls when shields are depleted. |
| **Tougher Times ↔ Safer Spaces** | Vanilla rolls Tougher Times first, then runs Safer Spaces *without* checking `!damageInfo.rejected` — so a hit already blocked by Tougher Times still wastes Safer Spaces and puts it on cooldown. | Prevents double-consumption on blocked hits.<br>**TougherTimesFirst** *(default)*: Tougher Times rolls first, preserving Safer Spaces.<br>**SaferSpacesFirst**: Safer Spaces blocks first; Tougher Times rolls while Safer Spaces is on cooldown. |
| **Runald's & Kjaro's Bands ↔ Singularity Band** | Vanilla uses `if (ElementalRingsReady) ... else if (ElementalRingVoidReady)` — only one triggers per ≥400% hit. | **BothFireSimultaneously** *(default)*: Both fire on the same ≥400% hit.<br>**RegularFirstAlternating**: Vanilla `else if` order.<br>**SingularityFirstAlternating**: Singularity Band triggers first; regular bands trigger on the next ≥400% hit. |
| **Dio's Best Friend ↔ Pluripotent Larva** | Dio's always revives first; when Larva revives, it force-corrupts all corruptible items in your inventory. | **Revive Priority**: **DiosFirst** *(default)* or **LarvaFirst**.<br>**Active Corruption Behavior** (also applies to Nautilus *Rebirth*): **RespectPerItemToggles** *(default)*, **AllowAllActiveCorruption**, or **BlockAllActiveCorruption**. |

The remaining 10 vanilla pairs (**Polylute/Ukulele**, **Needletick/Tri-Tip Dagger**, **Lost Seer's Lenses/Lens-Maker's Glasses**, **Voidsent Flame/Will-o'-the-Wisp**, **Weeping Fungus/Bustling Fungus**, **Lysate Cell/Fuel Cell**, **Tentabauble/Chronobauble**, **Encrusted Key/Rusted Key**, **Benthic Bloom/57 Leaf Clover**, and **Newly Hatched Zoea/Boss Items**) use independent vanilla code paths and function cleanly side-by-side without conflict.

---

## Building & Packaging

```bash
# Build Release DLL
dotnet build src/ArtifactOfCoexistence/ArtifactOfCoexistence.csproj -c Release

# Run automated unit & MonoMod IL verification tests
dotnet test tests/ArtifactOfCoexistence.Tests/ArtifactOfCoexistence.Tests.csproj

# Package Thunderstore zip into dist/
./scripts/package-thunderstore.sh
```
