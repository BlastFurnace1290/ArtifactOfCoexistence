using System;
using System.Reflection;
using ArtifactOfCoexistence.Hooks;
using MonoMod.Cil;
using MonoMod.Utils;
using Xunit;

namespace ArtifactOfCoexistence.Tests
{
    /// <summary>
    /// Executes our actual MonoMod IL patch helper (TryPatchElseBranchToAllowFallthrough)
    /// against compiled methods mirroring RoR2's exact AtG/PlasmaShrimp and Bands/SingularityBand
    /// control-flow shapes, verifying both bytecode execution and downstream anchor preservation.
    /// </summary>
    public sealed class ElseBranchILPatchTests
    {
        private static bool _allowFallthrough;
        private static int _voidMarkerToken = 1;
        private static int _postBlockCounter;

        private static bool TestAllowFallthrough() => _allowFallthrough;

        // Mirrors GlobalEventManager.ProcessHitEnemy AtG vs Plasma Shrimp (with code following the if/else block):
        //   if (atgCount > 0) { if (atgRoll) { result |= 1; } }
        //   else { if (shrimpCount > 0 && shield > 0) { result |= 2; } }
        //   _postBlockCounter++;
        private static int SampleAtGPlasmaShrimp(int atgCount, bool atgRoll, int shrimpCount, float shield)
        {
            int result = 0;
            if (atgCount > 0)
            {
                if (atgRoll)
                {
                    result |= 1;
                }
            }
            else
            {
                int marker = _voidMarkerToken;
                if (shrimpCount > 0 && shield > 0f && marker > 0)
                {
                    result |= 2;
                }
            }

            _postBlockCounter++;
            return result;
        }

        // Mirrors GlobalEventManager.ProcessHitEnemy Regular Bands vs Singularity Band:
        //   if (regularReady) { result |= 1; }
        //   else if (voidReady) { result |= 2; }
        //   _postBlockCounter++;
        private static int SampleBands(bool regularReady, bool voidReady)
        {
            int result = 0;
            if (regularReady)
            {
                result |= 1;
            }
            else if (voidReady)
            {
                int marker = _voidMarkerToken;
                if (marker > 0)
                {
                    result |= 2;
                }
            }

            _postBlockCounter++;
            return result;
        }

        [Fact]
        public void TryPatchElseBranch_AtGAndPlasmaShrimp_ExecutesAllFivePathsCorrectly()
        {
            MethodInfo source = typeof(ElseBranchILPatchTests).GetMethod(
                nameof(SampleAtGPlasmaShrimp),
                BindingFlags.NonPublic | BindingFlags.Static);

            using DynamicMethodDefinition dmd = new DynamicMethodDefinition(source);
            using ILContext il = new ILContext(dmd.Definition);

            bool patched = false;
            bool anchorPreserved = false;

            il.Invoke(ctx =>
            {
                ILCursor markerCursor = new ILCursor(ctx);
                Assert.True(markerCursor.TryGotoNext(
                    MoveType.Before,
                    x => x.MatchLdsfld(typeof(ElseBranchILPatchTests), nameof(_voidMarkerToken))));

                patched = CornerCaseHooks.TryPatchElseBranchToAllowFallthrough(
                    ctx,
                    blockAStartIndex: 0,
                    blockBReferenceIndex: markerCursor.Index,
                    allowFallthroughMethodName: nameof(TestAllowFallthrough),
                    declaringType: typeof(ElseBranchILPatchTests));

                // Downstream anchor (like Quality's MissileVoid hook) MUST still exist cleanly in the patched IL.
                ILCursor verifyAnchor = new ILCursor(ctx);
                anchorPreserved = verifyAnchor.TryGotoNext(
                    x => x.MatchLdsfld(typeof(ElseBranchILPatchTests), nameof(_voidMarkerToken)));
            });

            Assert.True(patched);
            Assert.True(anchorPreserved);

            var fn = (Func<int, bool, int, float, int>)DMDCecilGenerator.Generate(dmd).CreateDelegate(typeof(Func<int, bool, int, float, int>));

            // 1. BothFire (fallthrough ON): AtG hits AND Plasma Shrimp fires -> bitmask 3
            _allowFallthrough = true;
            Assert.Equal(3, fn(1, true, 1, 25f));

            // 2. BothFire (fallthrough ON): AtG FAILS 10% roll -> Plasma Shrimp STILL fires -> bitmask 2
            Assert.Equal(2, fn(1, false, 1, 25f));

            // 3. BothFire (fallthrough ON): AtG hits, shield is 0 -> only AtG fires -> bitmask 1
            Assert.Equal(1, fn(1, true, 1, 0f));

            // 4. BothFire (fallthrough ON): No AtG, has Plasma Shrimp + shield -> Plasma Shrimp fires -> bitmask 2
            Assert.Equal(2, fn(0, false, 1, 25f));

            // 5. Vanilla / AtGOnly (fallthrough OFF): AtG present suppresses Plasma Shrimp even when AtG fails roll
            _allowFallthrough = false;
            Assert.Equal(1, fn(1, true, 1, 25f));
            Assert.Equal(0, fn(1, false, 1, 25f));
            Assert.Equal(2, fn(0, false, 1, 25f));
        }

        [Fact]
        public void TryPatchElseBranch_BandsAndSingularityBand_ExecutesSimultaneousAndAlternatingCorrectly()
        {
            MethodInfo source = typeof(ElseBranchILPatchTests).GetMethod(
                nameof(SampleBands),
                BindingFlags.NonPublic | BindingFlags.Static);

            using DynamicMethodDefinition dmd = new DynamicMethodDefinition(source);
            using ILContext il = new ILContext(dmd.Definition);

            bool patched = false;

            il.Invoke(ctx =>
            {
                ILCursor markerCursor = new ILCursor(ctx);
                Assert.True(markerCursor.TryGotoNext(
                    MoveType.Before,
                    x => x.MatchLdsfld(typeof(ElseBranchILPatchTests), nameof(_voidMarkerToken))));

                patched = CornerCaseHooks.TryPatchElseBranchToAllowFallthrough(
                    ctx,
                    blockAStartIndex: 0,
                    blockBReferenceIndex: markerCursor.Index,
                    allowFallthroughMethodName: nameof(TestAllowFallthrough),
                    declaringType: typeof(ElseBranchILPatchTests));
            });

            Assert.True(patched);

            var fn = (Func<bool, bool, int>)DMDCecilGenerator.Generate(dmd).CreateDelegate(typeof(Func<bool, bool, int>));

            // Simultaneous (fallthrough ON): both bands fire on the same >=400% hit -> bitmask 3
            _allowFallthrough = true;
            Assert.Equal(3, fn(true, true));
            Assert.Equal(1, fn(true, false));
            Assert.Equal(2, fn(false, true));
            Assert.Equal(0, fn(false, false));

            // Alternating (fallthrough OFF): regular bands fire first, Singularity waits -> bitmask 1
            _allowFallthrough = false;
            Assert.Equal(1, fn(true, true));
            Assert.Equal(2, fn(false, true));
            Assert.Equal(0, fn(false, false));
        }
    }
}
