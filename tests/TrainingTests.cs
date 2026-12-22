using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Serialization;
using BepInEx;
using BepInEx.Logging;
using Game;
using HarmonyLib;
using Skill = Game.CharacterStats.SkillType;
using Log = System.Console;

// Run the real training handlers before applying the mod, while it is active and after removal.
// Only this test process substitutes scene objects. No game or save file is written.
public static class TrainingTests
{
    static readonly MethodInfo load = AccessTools.Method(typeof(UISkillTrainingUpgrade), "LoadSkill");
    static readonly MethodInfo click = AccessTools.Method(typeof(UISkillTrainingManager), "OnTrainButtonClicked");
    static readonly MethodInfo info = AccessTools.Method(typeof(UISkillTrainingManager), "LoadSelectedCharacterInformation");
    static CharacterStats person;
    static UISkillTrainingManager screen;
    static UISkillTrainingUpgrade row;
    static SkillTrainer trainer;
    static Game.PlayerInventory inventory;
    static Game.Player player;
    static bool enabled;
    static string error;
    static string label;
    static int paid, awards, refreshes;

    static T Empty<T>() { return (T)FormatterServices.GetUninitializedObject(typeof(T)); }
    static void Set(object target, string name, object value) { AccessTools.Field(target.GetType(), name).SetValue(target, value); }
    static void Check(bool condition, string test) { if (!condition) throw new Exception("FAIL " + test); }

    static void Init()
    {
        person = Empty<CharacterStats>();
        person.Level = 10;
        person.StealthSkill = 2;
        Set(person, "m_skillXP", new int[50]);
        screen = Empty<UISkillTrainingManager>();
        row = Empty<UISkillTrainingUpgrade>();
        trainer = Empty<SkillTrainer>();
        trainer.maxSkillLevel = 15;
        Set(screen, "m_selectedCharacter", person);
        Set(screen, "m_trainer", trainer);
        inventory = Empty<Game.PlayerInventory>();
        inventory.currencyTotalValue = 2000f;
        player = Empty<Game.Player>();
        var data = Empty<StatsData>();
        data.SkillTrainingCostPerRank = 10f;
        data.GlobalSkillRankExponent = 1f;
        AccessTools.Field(typeof(StatsData), "s_instance").SetValue(null, data);
    }

    // Stub only the services and scene objects that require a running game.
    public static class Scene
    {
        public static float GetSkillPerRankMultiplier(StatsData d, Skill s) { return 10; }
        public static string GetText(int id) {
            switch (id) {
                case 4458: return "Ranks trainable this level: {0}";
                case 3330: return "No Limit";
                case 291: return "{0}/{1}";
                default: return id.ToString();
            }
        }
        public static string Name(SDK.CharacterStats p) { return "Test character"; }
        public static void set_text(UILabel widget, string text) { label = text; }
        public static void set_color(UIWidget widget, UnityEngine.Color c) {}
        public static void set_fillAmount(UISprite widget, float amount) {}
        public static string GetSkillTypeString(Skill s) { return s.ToString(); }
        public static UnityEngine.Color FetchColor(UIGlobalColor.ColorLookupID id) { return new UnityEngine.Color(); }
        public static int GetEffectiveTrainableSkillLevel(SkillTrainer t) { return t.maxSkillLevel; }
        public static Game.Player get_s_playerCharacter() { return player; }
        public static Game.PlayerInventory GetComponent(UnityEngine.Component c) { return inventory; }
        public static bool op_Equality(UnityEngine.Object a, UnityEngine.Object b) { return object.ReferenceEquals(a, b); }
        public static bool op_Implicit(UnityEngine.Object a) { return false; }
        public static Game.TelemetryManager get_Instance() { return null; }
        public static void ShowCost(UICostView w, int cost, bool canPay) {
            Check(cost == (person.StealthSkill + 1) * 10, "price shown");
            Check(canPay == ((float)inventory.currencyTotalValue >= cost), "affordability");
        }
        public static bool get_IsEnabled(UIMultiSpriteImageButton b) { return enabled; }
        public static void set_IsEnabled(UIMultiSpriteImageButton b, bool val) { enabled = val; }
        public static UIMessageBox ShowMessageBox(UIMessageBox.UIDialogButtons buttons, string title, string body) {
            error = body; return null;
        }
        public static bool ShowWindow(UIHudWindow w) { return true; }
        public static void SPlay(UIAudioList.UIAudioType id) {}
        public static int RemoveCurrency(SDK.PlayerInventory inv, float cost, int arg) {
            Check(cost == (person.StealthSkill + 1) * 10, "charge");
            inv.currencyTotalValue = (float)inv.currencyTotalValue - cost;
            paid++;
            return 1;
        }
        public static int CalculateAndApplySkillXP(CharacterStats p, Skill s, int amount, AttackBase attack, int a, int b) {
            Check(s == Skill.Stealth && amount == (p.StealthSkill + 1) * 10, "XP");
            awards++;
            p.StealthSkill++;
            return amount;
        }
        public static void Reload(UISkillTrainingManager m) { refreshes++; }
    }

    // Apply test doubles after the production transpilers so they see the unmodified IL.
    [HarmonyPriority(Priority.Last)]
    static IEnumerable<CodeInstruction> SubstituteScene(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        int writes = 0;
        foreach (var i in instructions)
        {
            var m = i.operand as MethodInfo;
            if (m != null && (m.Name != "get_Instance" || m.DeclaringType == typeof(Game.TelemetryManager))
                && (m.Name != "op_Implicit" || m.DeclaringType == typeof(UnityEngine.Object)))
            {
                var sub = typeof(Scene).GetMethod(m.Name);
                if (sub != null)
                {
                    i.opcode = OpCodes.Call;
                    i.operand = sub;
                }
            }
            yield return i;
            if (original == info && m != null && m.Name == "set_text" && ++writes == 3)
                yield return new CodeInstruction(OpCodes.Ret); // stop before the unrelated level progress bar
        }
    }

    static void Buy(bool expected, string failure)
    {
        enabled = !expected;
        error = "";
        load.Invoke(row, new object[] { person, Skill.Stealth, trainer.maxSkillLevel });
        Check(enabled == expected, "button, expected " + expected);
        int charges = paid;
        float money = inventory.currencyTotalValue;
        int rank = person.StealthSkill;
        click.Invoke(screen, new object[] { row });
        Check(error == failure, "failure reason, expected " + failure + ", got " + error);
        Check(paid == charges + (expected ? 1 : 0) && awards == paid && refreshes == paid, "single payment, XP and reload");
        Check((float)inventory.currencyTotalValue == money - (expected ? 10 * (rank + 1) : 0), "funds");
        Check(person.StealthSkill == rank + (expected ? 1 : 0), "rank");
    }

    public static int Main()
    {
        try
        {
            Log.WriteLine("Mono " + Environment.Version + " / " + typeof(Harmony).Assembly.GetName().FullName);
            var plugin = Empty<UnlimitedTraining.Plugin>();
            var meta = MetadataHelper.GetMetadata(plugin);
            Check(meta.Name == "Unlimited Training" && meta.GUID == "tyranny.unlimitedtraining", "plugin metadata");
            Check(meta.Version.ToString() == plugin.GetType().Assembly.GetName().Version.ToString(3), "plugin version");
            var logger = new ManualLogSource(meta.Name);
            logger.LogEvent += (sender, message) => Log.WriteLine(message.Data);
            Set(plugin, "<Logger>k__BackingField", logger);
            Log.WriteLine("PASS BepInEx metadata " + meta.Name + " " + meta.Version + " (" + meta.GUID + ")");
            var mod = new Harmony(meta.GUID);
            var scene = new Harmony("offline.scene");
            Init();
            foreach (var m in new[] { load, click, info })
                scene.Patch(m, transpiler: new HarmonyMethod(typeof(TrainingTests), "SubstituteScene"));
            person.PossibleSkillTrainings = 0;
            Buy(false, "2132");
            info.Invoke(screen, null);
            Check(label == "Ranks trainable this level: 0", "original label");
            Log.WriteLine("PASS Original blocks at zero");

            AccessTools.Method(plugin.GetType(), "Awake").Invoke(plugin, null);
            int patchCount = 0;
            foreach (var method in mod.GetPatchedMethods())
            {
                Check(method == load || method == click || method == info, "patch targets");
                patchCount++;
            }
            Check(patchCount == 3, "all three patches applied");
            person.PossibleSkillTrainings = 0;
            info.Invoke(screen, null);
            Check(label == "Ranks trainable this level: No Limit", "localized label " + label);
            Log.WriteLine("PASS Counter reads " + label);

            for (int n = 0; n < 8; n++)
            {
                Buy(true, "");
                Check(person.PossibleSkillTrainings == 0 && person.Level == 10, "zero stored balance and same level");
            }
            Log.WriteLine("PASS Eight purchases from zero at one level, correct costs, XP and refreshes");

            person.PossibleSkillTrainings = 3;
            Buy(true, "");
            Check(person.PossibleSkillTrainings == 3, "positive stored balance unchanged");
            Log.WriteLine("PASS Positive saved balance unchanged");

            inventory.currencyTotalValue = 119f;
            Buy(false, "2128");
            Log.WriteLine("PASS One copper short blocks both button and purchase");

            inventory.currencyTotalValue = 120f;
            Buy(true, "");
            Log.WriteLine("PASS Exact price accepted");

            inventory.currencyTotalValue = 2000f;
            trainer.maxSkillLevel = person.StealthSkill;
            Buy(false, "2129");
            Log.WriteLine("PASS Skill at trainer limit blocks button and purchase");

            trainer.maxSkillLevel = 50;
            mod.UnpatchSelf();
            info.Invoke(screen, null);
            Check(label == "Ranks trainable this level: 3", "label after unpatch");
            Buy(true, "");
            Check(person.PossibleSkillTrainings == 2, "vanilla decrement");
            person.PossibleSkillTrainings = 0;
            Buy(false, "2132");
            Log.WriteLine("PASS Removed mod, original counter, decrement and limit restored");

            scene.UnpatchSelf();
            return 0;
        }
        catch (Exception error)
        {
            Log.WriteLine(error.ToString());
            return 1;
        }
    }
}
