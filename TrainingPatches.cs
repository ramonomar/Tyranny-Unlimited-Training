using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using HarmonyLib;

namespace UnlimitedTraining
{
    [HarmonyPatch]
    internal static class TrainingPatches
    {
        private const int NoLimitTextId = 3330;
        private const string BalanceProperty = nameof(CharacterStats.PossibleSkillTrainings);
        private static readonly MethodInfo ReadBalance = AccessTools.PropertyGetter(typeof(CharacterStats), BalanceProperty)
            ?? throw new MissingMethodException(typeof(CharacterStats).FullName, "get_" + BalanceProperty);
        private static readonly MethodInfo WriteBalance = AccessTools.PropertySetter(typeof(CharacterStats), BalanceProperty)
            ?? throw new MissingMethodException(typeof(CharacterStats).FullName, "set_" + BalanceProperty);

        // Both checks branch past the "no training left" error when the balance is positive.
        // Discard the character on the stack and always take that same branch.
        private static CodeMatcher SkipBalanceCheck(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions)
                .MatchStartForward(new CodeMatch(OpCodes.Callvirt, ReadBalance), OpCodes.Ldc_I4_0, OpCodes.Bgt)
                .ThrowIfInvalid("Could not locate the skill training balance check.")
                .SetAndAdvance(OpCodes.Pop, null)
                .SetAndAdvance(OpCodes.Nop, null)
                .SetOpcodeAndAdvance(OpCodes.Br);
        }

        [HarmonyPatch(typeof(UISkillTrainingUpgrade), nameof(UISkillTrainingUpgrade.LoadSkill))]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> EnableTraining(IEnumerable<CodeInstruction> instructions)
        {
            return SkipBalanceCheck(instructions).InstructionEnumeration();
        }

        [HarmonyPatch(typeof(UISkillTrainingManager), "OnTrainButtonClicked")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> PurchaseTraining(IEnumerable<CodeInstruction> instructions)
        {
            // Remove only character.PossibleSkillTrainings-- between the payment and XP award.
            return SkipBalanceCheck(instructions)
                .MatchStartForward(OpCodes.Dup, new CodeMatch(OpCodes.Callvirt, ReadBalance),
                    OpCodes.Ldc_I4_1, OpCodes.Sub, new CodeMatch(OpCodes.Callvirt, WriteBalance))
                .ThrowIfInvalid("Could not locate the skill training balance decrement.")
                .SetAndAdvance(OpCodes.Pop, null)
                .RemoveInstructions(4)
                .InstructionEnumeration();
        }

        [HarmonyPatch(typeof(UISkillTrainingManager), "LoadSelectedCharacterInformation")]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> ShowNoLimit(IEnumerable<CodeInstruction> instructions)
        {
            // Keep the game's localized format string and supply its own "No Limit" translation.
            return new CodeMatcher(instructions)
                .MatchStartForward(new CodeMatch(OpCodes.Callvirt, ReadBalance), new CodeMatch(OpCodes.Box, typeof(int)))
                .ThrowIfInvalid("Could not locate the skill training balance label.")
                .SetAndAdvance(OpCodes.Pop, null)
                .SetAndAdvance(OpCodes.Ldc_I4, NoLimitTextId)
                .Insert(CodeInstruction.Call(typeof(SDK.GUIUtils), nameof(SDK.GUIUtils.GetText), new[] { typeof(int) }))
                .InstructionEnumeration();
        }
    }
}
