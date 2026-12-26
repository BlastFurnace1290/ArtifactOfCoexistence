using System;
using System.Collections.Generic;
using ArtifactOfCoexistence.Artifact;
using ArtifactOfCoexistence.Compat;
using ArtifactOfCoexistence.Config;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using RoR2;

namespace ArtifactOfCoexistence.Hooks
{
    /// <summary>
    /// Surgical IL hooks for the four vanilla void/non-void coexistence corner cases:
    /// 1. Tougher Times vs Safer Spaces (prevents double-consume bug + configurable order)
    /// 2. AtG Missile Mk. 1 vs Plasma Shrimp (fixes vanilla else-gate disabling Plasma Shrimp + configurable mode)
    /// 3. Runald's/Kjaro's Bands vs Singularity Band (simultaneous or alternating priority)
    /// 4. Dio's Best Friend vs Pluripotent Larva (configurable revive priority)
    ///
    /// Every hook is explicitly designed to preserve all IL match anchors used by Goorakh's Quality mod.
    /// </summary>
    internal static class CornerCaseHooks
    {
        internal static void Init()
        {
            IL.RoR2.HealthComponent.TakeDamageProcess += HealthComponent_TakeDamageProcess;
            IL.RoR2.GlobalEventManager.ProcessHitEnemy += GlobalEventManager_ProcessHitEnemy;
            IL.RoR2.CharacterMaster.TryReviveOnBodyDeath += CharacterMaster_TryReviveOnBodyDeath;
        }

        internal static void Dispose()
        {
            IL.RoR2.HealthComponent.TakeDamageProcess -= HealthComponent_TakeDamageProcess;
            IL.RoR2.GlobalEventManager.ProcessHitEnemy -= GlobalEventManager_ProcessHitEnemy;
            IL.RoR2.CharacterMaster.TryReviveOnBodyDeath -= CharacterMaster_TryReviveOnBodyDeath;
        }

        // =====================================================================
        // 1. Tougher Times vs Safer Spaces (HealthComponent.TakeDamageProcess)
        // =====================================================================
        private static void HealthComponent_TakeDamageProcess(ILContext il)
        {
            if (!TryFindParameter(il.Method, typeof(DamageInfo), out ParameterDefinition damageInfoParam))
            {
                Log.Error("[CornerCaseHooks] HealthComponent.TakeDamageProcess: Could not find DamageInfo parameter.");
                return;
            }

            // 1a. SaferSpacesFirst: optionally skip Tougher Times roll when Safer Spaces is ready.
            ILCursor bearCursor = new ILCursor(il);
            if (bearCursor.TryGotoNext(
                    MoveType.After,
                    x => x.MatchLdflda<HealthComponent>(nameof(HealthComponent.itemCounts)) ||
                         x.MatchLdfld<HealthComponent>(nameof(HealthComponent.itemCounts)),
                    x => x.MatchLdfld<HealthComponent.ItemCounts>(nameof(HealthComponent.ItemCounts.bear))))
            {
                bearCursor.Emit(OpCodes.Ldarg_0);
                bearCursor.Emit(OpCodes.Ldarg, damageInfoParam);
                bearCursor.EmitDelegate<Func<int, HealthComponent, DamageInfo, int>>(FilterBearCountForSaferSpaces);
            }
            else
            {
                Log.Warning("[CornerCaseHooks] HealthComponent.TakeDamageProcess: Could not find itemCounts.bear anchor; SaferSpacesFirst ordering unavailable.");
            }

            // 1b. Prevent double-consume: do NOT consume Safer Spaces if damageInfo.rejected is already true
            // (e.g. blocked by Tougher Times). Hooks HasBuff(BearVoidReady) rather than RemoveBuff so
            // Quality's BearVoid IL hook on RemoveBuff remains completely untouched.
            ILCursor bearVoidCursor = new ILCursor(il);
            if (bearVoidCursor.TryGotoNext(
                    MoveType.After,
                    x => x.MatchLdsfld(typeof(DLC1Content.Buffs), nameof(DLC1Content.Buffs.BearVoidReady)),
                    x => x.MatchCallOrCallvirt<CharacterBody>(nameof(CharacterBody.HasBuff))))
            {
                bearVoidCursor.Emit(OpCodes.Ldarg, damageInfoParam);
                bearVoidCursor.EmitDelegate<Func<bool, DamageInfo, bool>>(FilterBearVoidReady);
            }
            else
            {
                Log.Warning("[CornerCaseHooks] HealthComponent.TakeDamageProcess: Could not find HasBuff(BearVoidReady) anchor; Safer Spaces double-consume guard unavailable.");
            }
        }

        private static int FilterBearCountForSaferSpaces(int bearCount, HealthComponent self, DamageInfo damageInfo)
        {
            if (bearCount <= 0 || !self || !self.body || damageInfo == null)
                return bearCount;

            bool hasBearVoidReady = self.body.HasBuff(DLC1Content.Buffs.BearVoidReady);
            bool bypassBlock = (damageInfo.damageType & DamageType.BypassBlock) != DamageType.Generic;

            if (CoexistenceConfig.Rules.ShouldSkipTougherTimesForSaferSpaces(
                    CoexistenceArtifact.IsActive,
                    hasBearVoidReady,
                    damageInfo.rejected,
                    damageInfo.damage,
                    bypassBlock))
            {
                return 0;
            }

            return bearCount;
        }

        private static bool FilterBearVoidReady(bool hasBearVoidReady, DamageInfo damageInfo)
        {
            if (!hasBearVoidReady || damageInfo == null)
                return hasBearVoidReady;

            if (CoexistenceConfig.Rules.ShouldPreventSaferSpacesDoubleConsume(
                    CoexistenceArtifact.IsActive,
                    damageInfo.rejected))
            {
                return false;
            }

            return true;
        }

        // =====================================================================
        // 2 & 3. AtG vs Plasma Shrimp AND Bands vs Singularity Band
        //        (GlobalEventManager.ProcessHitEnemy)
        // =====================================================================
        private static void GlobalEventManager_ProcessHitEnemy(ILContext il)
        {
            if (!TryFindParameter(il.Method, typeof(DamageInfo), out ParameterDefinition damageInfoParam))
            {
                Log.Error("[CornerCaseHooks] GlobalEventManager.ProcessHitEnemy: Could not find DamageInfo parameter.");
                return;
            }

            PatchAtGAndPlasmaShrimp(il, damageInfoParam);
            PatchElementalBands(il, damageInfoParam);
        }

        private static void PatchAtGAndPlasmaShrimp(ILContext il, ParameterDefinition damageInfoParam)
        {
            ILCursor c = new ILCursor(il);

            // Locate `inventory.GetItemCountEffective(RoR2Content.Items.Missile)` (or GetItemCount)
            if (!c.TryGotoNext(
                    MoveType.After,
                    x => x.MatchLdsfld(typeof(RoR2Content.Items), nameof(RoR2Content.Items.Missile)),
                    x => MatchInventoryItemCountCall(x)))
            {
                Log.Warning("[CornerCaseHooks] GlobalEventManager.ProcessHitEnemy: Could not find RoR2Content.Items.Missile anchor.");
                return;
            }

            int afterAtGCountIndex = c.Index;

            // 2a. Optionally suppress AtG when PlasmaShrimpOnlyWhileShielded is selected.
            c.Emit(OpCodes.Ldarg, damageInfoParam);
            c.EmitDelegate<Func<int, DamageInfo, int>>(FilterAtGMissileCount);

            // 2b. Locate `DLC1Content.Items.MissileVoid` in the else-branch.
            ILCursor voidCursor = new ILCursor(il) { Index = c.Index };
            if (!voidCursor.TryGotoNext(
                    MoveType.Before,
                    x => x.MatchLdsfld(typeof(DLC1Content.Items), nameof(DLC1Content.Items.MissileVoid))))
            {
                Log.Warning("[CornerCaseHooks] GlobalEventManager.ProcessHitEnemy: Could not find DLC1Content.Items.MissileVoid anchor.");
                return;
            }

            // Walk backward from `ldsfld MissileVoid` to find the unconditional `br` ending the `if (missileCount > 0)` block.
            if (!TryPatchElseBranchToAllowFallthrough(
                    il,
                    afterAtGCountIndex,
                    voidCursor.Index,
                    nameof(ShouldAllowPlasmaShrimpAfterAtG),
                    typeof(CornerCaseHooks)))
            {
                Log.Warning("[CornerCaseHooks] GlobalEventManager.ProcessHitEnemy: Could not find else-branch jump between AtG Missile and Plasma Shrimp.");
            }
        }

        private static int FilterAtGMissileCount(int atgCount, DamageInfo damageInfo)
        {
            if (atgCount <= 0 || damageInfo == null || !damageInfo.attacker)
                return atgCount;

            if (!CoexistenceArtifact.IsActive ||
                CoexistenceConfig.Rules.MissileBehavior != AtGPlasmaShrimpBehavior.PlasmaShrimpOnlyWhileShielded)
            {
                return atgCount;
            }

            CharacterBody attackerBody = damageInfo.attacker.GetComponent<CharacterBody>();
            if (!attackerBody || !attackerBody.inventory || !attackerBody.healthComponent)
                return atgCount;

            bool hasPlasmaShrimp = QualityCompat.HasAnyEffectiveItem(attackerBody.inventory, DLC1Content.Items.MissileVoid.itemIndex);
            if (CoexistenceConfig.Rules.ShouldSkipAtGForPlasmaShrimp(
                    true,
                    hasPlasmaShrimp,
                    attackerBody.healthComponent.shield))
            {
                return 0;
            }

            return atgCount;
        }

        private static bool ShouldAllowPlasmaShrimpAfterAtG()
        {
            return CoexistenceConfig.Rules.ShouldAllowPlasmaShrimpAfterAtG(CoexistenceArtifact.IsActive);
        }

        private static void PatchElementalBands(ILContext il, ParameterDefinition damageInfoParam)
        {
            ILCursor c = new ILCursor(il);

            // Locate `body.HasBuff(RoR2Content.Buffs.ElementalRingsReady)`
            if (!c.TryGotoNext(
                    MoveType.After,
                    x => x.MatchLdsfld(typeof(RoR2Content.Buffs), nameof(RoR2Content.Buffs.ElementalRingsReady)),
                    x => x.MatchCallOrCallvirt<CharacterBody>(nameof(CharacterBody.HasBuff))))
            {
                Log.Warning("[CornerCaseHooks] GlobalEventManager.ProcessHitEnemy: Could not find ElementalRingsReady anchor.");
                return;
            }

            int afterRegularBandsCheckIndex = c.Index;

            // 3a. Optionally defer regular bands when SingularityFirstAlternating is selected.
            c.Emit(OpCodes.Ldarg, damageInfoParam);
            c.EmitDelegate<Func<bool, DamageInfo, bool>>(FilterRegularBandsReady);

            // 3b. Locate `DLC1Content.Buffs.ElementalRingVoidReady` in the else-if branch.
            ILCursor voidBandCursor = new ILCursor(il) { Index = c.Index };
            if (!voidBandCursor.TryGotoNext(
                    MoveType.Before,
                    x => x.MatchLdsfld(typeof(DLC1Content.Buffs), nameof(DLC1Content.Buffs.ElementalRingVoidReady))))
            {
                Log.Warning("[CornerCaseHooks] GlobalEventManager.ProcessHitEnemy: Could not find ElementalRingVoidReady anchor.");
                return;
            }

            // Walk backward from `ldsfld ElementalRingVoidReady` to find the unconditional `br` ending the regular bands block.
            if (!TryPatchElseBranchToAllowFallthrough(
                    il,
                    afterRegularBandsCheckIndex,
                    voidBandCursor.Index,
                    nameof(ShouldAllowSingularityAfterRegularBands),
                    typeof(CornerCaseHooks)))
            {
                Log.Warning("[CornerCaseHooks] GlobalEventManager.ProcessHitEnemy: Could not find else-branch jump between ElementalRings and ElementalRingVoid.");
            }
        }

        private static bool FilterRegularBandsReady(bool hasRegularBandsReady, DamageInfo damageInfo)
        {
            if (!hasRegularBandsReady || damageInfo == null || !damageInfo.attacker)
                return hasRegularBandsReady;

            if (!CoexistenceArtifact.IsActive ||
                CoexistenceConfig.Rules.BandBehavior != BandCoexistenceBehavior.SingularityFirstAlternating)
            {
                return hasRegularBandsReady;
            }

            CharacterBody attackerBody = damageInfo.attacker.GetComponent<CharacterBody>();
            if (!attackerBody)
                return hasRegularBandsReady;

            bool hasSingularityReady = attackerBody.HasBuff(DLC1Content.Buffs.ElementalRingVoidReady);
            if (CoexistenceConfig.Rules.ShouldSkipRegularBandsForSingularity(true, hasSingularityReady))
            {
                return false;
            }

            return true;
        }

        private static bool ShouldAllowSingularityAfterRegularBands()
        {
            return CoexistenceConfig.Rules.ShouldAllowSingularityAfterRegularBands(CoexistenceArtifact.IsActive);
        }

        /// <summary>
        /// Converts an `if (A) { ... } else { B }` block into a runtime-configurable fallthrough:
        /// all exits from block A that originally jumped to `endOfElseLabel` are redirected to a
        /// small dispatch stub right before block B. If `allowFallthroughMethod()` returns true,
        /// execution falls straight into block B (preserving all downstream IL hooks inside B);
        /// otherwise it jumps to `endOfElseLabel` exactly like vanilla.
        /// </summary>
        internal static bool TryPatchElseBranchToAllowFallthrough(
            ILContext il,
            int blockAStartIndex,
            int blockBReferenceIndex,
            string allowFallthroughMethodName,
            Type declaringType)
        {
            var instrs = il.Instrs;

            // Find the closest unconditional `br`/`br.s` immediately preceding the block B reference
            // whose target lies strictly after `blockBReferenceIndex`.
            int brIndex = -1;
            ILLabel endOfElseLabel = null;
            Instruction endOfElseTarget = null;

            for (int i = blockBReferenceIndex - 1; i > blockAStartIndex; i--)
            {
                Instruction instr = instrs[i];
                if ((instr.OpCode == OpCodes.Br || instr.OpCode == OpCodes.Br_S) &&
                    TryGetBranchTarget(instr, out Instruction candidateTarget) &&
                    il.IndexOf(candidateTarget) > blockBReferenceIndex)
                {
                    brIndex = i;
                    endOfElseTarget = candidateTarget;
                    endOfElseLabel = instr.Operand as ILLabel ?? il.DefineLabel(candidateTarget);
                    break;
                }
            }

            if (brIndex < 0 || endOfElseLabel == null || endOfElseTarget == null)
                return false;

            // Collect all branches inside block A (from blockAStartIndex up to and including brIndex)
            // that currently jump to endOfElseTarget (this captures BOTH the final `br` AND any
            // early-exit `brfalse` such as a failed AtG 10% proc roll!).
            List<Instruction> blockAExitBranches = new List<Instruction>();
            for (int i = blockAStartIndex; i <= brIndex; i++)
            {
                Instruction instr = instrs[i];
                if (TryGetBranchTarget(instr, out Instruction branchTarget) && branchTarget == endOfElseTarget)
                {
                    blockAExitBranches.Add(instr);
                }
            }

            var methodInfo = declaringType.GetMethod(
                allowFallthroughMethodName,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);

            if (methodInfo == null)
                return false;

            // Insert our 2-instruction stub right after `brIndex` (before `blockBStartInstr`).
            // IMPORTANT: Use MoveType.After on brIndex so existing labels pointing to `blockBStartInstr`
            // (such as `if (missileCount <= 0)` jumping into the else block) STILL land directly on
            // `blockBStartInstr` and do NOT run the stub!
            ILCursor stubCursor = new ILCursor(il);
            stubCursor.Goto(brIndex, MoveType.After);

            stubCursor.Emit(OpCodes.Call, il.Import(methodInfo));
            Instruction stubStartInstr = stubCursor.Prev;
            stubCursor.Emit(OpCodes.Brfalse, endOfElseLabel);

            ILLabel stubLabel = il.DefineLabel(stubStartInstr);

            // Redirect every exit branch of block A to land on our stub instead of skipping block B unconditionally.
            foreach (Instruction branchInstr in blockAExitBranches)
            {
                branchInstr.Operand = stubLabel;
            }

            return true;
        }

        private static bool TryGetBranchTarget(Instruction instr, out Instruction target)
        {
            if (instr.Operand is ILLabel label && label.Target != null)
            {
                target = label.Target;
                return true;
            }

            if (instr.Operand is Instruction rawTarget)
            {
                target = rawTarget;
                return true;
            }

            target = null;
            return false;
        }

        // =====================================================================
        // 4. Dio's Best Friend vs Pluripotent Larva (CharacterMaster.TryReviveOnBodyDeath)
        // =====================================================================
        private static void CharacterMaster_TryReviveOnBodyDeath(ILContext il)
        {
            // Match vanilla's ExtraLife ItemTransformation block start.
            ILCursor extraLifeCursor = new ILCursor(il);
            int extraLifeVar = -1;
            if (!extraLifeCursor.TryGotoNext(
                    MoveType.AfterLabel,
                    x => x.MatchLdloca(out extraLifeVar),
                    x => x.MatchInitobj<Inventory.ItemTransformation>(),
                    x => x.MatchLdloca(extraLifeVar),
                    x => x.MatchLdsfld(typeof(RoR2Content.Items), nameof(RoR2Content.Items.ExtraLife))))
            {
                Log.Warning("[CornerCaseHooks] CharacterMaster.TryReviveOnBodyDeath: Could not find ExtraLife anchor; LarvaFirst revive priority unavailable.");
                return;
            }

            // Match vanilla's ExtraLifeVoid ItemTransformation block start.
            ILCursor extraLifeVoidCursor = new ILCursor(il) { Index = extraLifeCursor.Index };
            int extraLifeVoidVar = -1;
            if (!extraLifeVoidCursor.TryGotoNext(
                    MoveType.AfterLabel,
                    x => x.MatchLdloca(out extraLifeVoidVar),
                    x => x.MatchInitobj<Inventory.ItemTransformation>(),
                    x => x.MatchLdloca(extraLifeVoidVar),
                    x => x.MatchLdsfld(typeof(DLC1Content.Items), nameof(DLC1Content.Items.ExtraLifeVoid))))
            {
                Log.Warning("[CornerCaseHooks] CharacterMaster.TryReviveOnBodyDeath: Could not find ExtraLifeVoid anchor; LarvaFirst revive priority unavailable.");
                return;
            }

            // Define a label at the ExtraLifeVoid block start. Because this IL hook is registered in
            // Plugin.Awake() (before Quality's [SystemInitializer]), Quality's ExtraLife hook will insert
            // AFTER our branch (so it gets skipped in LarvaFirst mode) and Quality's ExtraLifeVoid hook
            // will insert AT voidReviveLabel via MoveType.AfterLabel (so Quality Larva revives first!).
            ILLabel voidReviveLabel = extraLifeVoidCursor.MarkLabel();

            extraLifeCursor.Emit(OpCodes.Ldarg_0);
            extraLifeCursor.EmitDelegate<Func<CharacterMaster, bool>>(ShouldPreferLarvaOverDios);
            extraLifeCursor.Emit(OpCodes.Brtrue, voidReviveLabel);
        }

        private static bool ShouldPreferLarvaOverDios(CharacterMaster master)
        {
            if (!master || !master.inventory)
                return false;

            if (!CoexistenceArtifact.IsActive ||
                CoexistenceConfig.Rules.RevivePriority != ExtraLifeRevivePriority.LarvaFirst)
            {
                return false;
            }

            bool hasDios = QualityCompat.HasAnyEffectiveItem(master.inventory, RoR2Content.Items.ExtraLife.itemIndex);
            bool hasLarva = QualityCompat.HasAnyEffectiveItem(master.inventory, DLC1Content.Items.ExtraLifeVoid.itemIndex);

            return CoexistenceConfig.Rules.ShouldPreferLarvaOverDios(true, hasDios, hasLarva);
        }

        // =====================================================================
        // IL Helpers
        // =====================================================================
        private static bool MatchInventoryItemCountCall(Instruction instr)
        {
            return instr.MatchCallOrCallvirt<Inventory>(nameof(Inventory.GetItemCountEffective)) ||
                   instr.MatchCallOrCallvirt<Inventory>(nameof(Inventory.GetItemCount));
        }

        private static bool TryFindParameter(MethodDefinition method, Type parameterType, out ParameterDefinition result)
        {
            foreach (ParameterDefinition param in method.Parameters)
            {
                if (param.ParameterType.FullName == parameterType.FullName)
                {
                    result = param;
                    return true;
                }
            }

            result = null;
            return false;
        }
    }
}
