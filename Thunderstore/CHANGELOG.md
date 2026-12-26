# Changelog

## 1.0.0
- Initial release of **Artifact of Coexistence**.
- Added the **Artifact of Coexistence**, interrupting void item corruption so void items and their uncorrupted counterparts can function side-by-side.
- Added dynamic **RiskOfOptions** configuration with one live toggle per void item (auto-discovering all vanilla and modded void items such as **Nautilus**), Enable All / Disable All buttons, and tier-sorted categories.
- Added configurable fixes for all vanilla void coexistence corner cases:
  - **AtG Missile Mk. 1 vs Plasma Shrimp**: Removes vanilla's `else` gate so Plasma Shrimp works alongside AtG (configurable: Both Fire / AtG Only / Plasma Shrimp Only While Shielded).
  - **Tougher Times vs Safer Spaces**: Fixes vanilla's double-consume bug where Safer Spaces was wasted on hits already blocked by Tougher Times (configurable: Tougher Times First / Safer Spaces First).
  - **Runald's & Kjaro's Bands vs Singularity Band**: Configurable simultaneous trigger or alternating priority on ≥400% hits.
  - **Dio's Best Friend vs Pluripotent Larva**: Configurable revive priority (Dio's First / Larva First) and active revive-corruption behavior (Respect Per-Item Toggles / Allow All / Block All).
- Added pickup notification restoration so uncorrupted item pickup banners still display when holding their void counterpart.
- Added dedicated soft-compatibility bridges for **Quality** (`com.Gorakh.ItemQualities`) and **Nautilus** (`com.Hex3.Nautilus`), verified alongside **Starstorm 2**.
