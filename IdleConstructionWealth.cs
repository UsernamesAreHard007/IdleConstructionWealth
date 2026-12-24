using System;
using System.Collections.Generic;
using System.Reflection;
using Aurora;
using AuroraPatch;
using HarmonyLib;

namespace IdleConstructionWealthMod
{
    // AuroraPatch derives Patch.Name from GetType().Name and Patch.Folder from
    // <AuroraDir>\Patches\<Name>, so this class name must match the deploy folder.
    public class IdleConstructionWealth : AuroraPatch.Patch
    {
        public override string Description =>
            "Construction capacity that is not allocated to any project is converted into " +
            "racial wealth (default 1 wealth per idle build point) and shown on the Wealth " +
            "screen as its own income category, 'Excess Factory Production'.";

        public override IEnumerable<string> Dependencies => new List<string>();

        protected override void Loaded(Harmony harmony)
        {
            IdleWealth.Owner = this;
            IdleWealth.InstallWealthCategory();

            // Aurora C# 3.3.1 (names in brackets are 2.7.1). i7 [h1] is the colony; i7.ew(decimal) [h1.eg] is
            // the per-population, per-increment update. Its argument is the length of the increment as a fraction
            // of a year: Aurora's own production routine multiplies annual capacity by it, and so do we.
            // i7.ew is overloaded several ways, so the candidate is also checked structurally: the real one calls
            // the production routine i7.e0(decimal, i7) [h1's production routine].
            MethodInfo target = IdleWealth.FindIncrementUpdate();
            if (target == null)
                throw new Exception("[IdleConstructionWealth] Could not find i7.ew(decimal), the per-population " +
                                    "increment update (or it no longer calls the production routine i7.e0). " +
                                    "The obfuscated names have probably shifted in this Aurora build.");

            harmony.Patch(target, null, new HarmonyMethod(
                AccessTools.Method(typeof(IdleWealth), nameof(IdleWealth.Postfix))), null, null);

            // a3.oj() [a0.n7()] is Aurora's periodic wealth routine: worker taxes and financial centres are each
            // booked there as one ledger entry per race (via aj.ck(amount, category)). We book our accumulated
            // income the same way so it appears under its own category. It is the only parameterless a3 method
            // that makes exactly two such wealth credits.
            MethodInfo monthly = IdleWealth.FindPeriodicWealthRoutine();
            if (monthly == null)
                throw new Exception("[IdleConstructionWealth] Could not find a3.oj(), the periodic wealth routine " +
                                    "(parameterless a3 method that credits wealth twice). " +
                                    "The obfuscated names have probably shifted in this Aurora build.");
            harmony.Patch(monthly, null, new HarmonyMethod(
                AccessTools.Method(typeof(IdleWealth), nameof(IdleWealth.MonthlyPostfix))), null, null);

            LogInfo(string.Format(
                "[IdleConstructionWealth] Active. {0} wealth per idle construction BP. Counting ordnance/fighter " +
                "factories: no. Minimum idle share to pay out: {1}%.",
                IdleWealth.WealthPerIdleBP, IdleWealth.MinIdlePercent));
        }
    }

    public static class IdleWealth
    {
        // ------------------------------------------------------------------ tuning knobs

        /// <summary>Wealth earned per build point of construction capacity that nobody used.
        /// 1.0 = one wealth per idle BP. Lower it (0.1, 0.25 ...) to make it a smaller bonus.</summary>
        public static decimal WealthPerIdleBP = 1.0m;

        /// <summary>Ignore colonies that have less than this percentage of capacity idle.
        /// 0 = pay for any idle capacity.</summary>
        public static decimal MinIdlePercent = 0m;

        /// <summary>Optional ceiling on wealth per colony per year (0 = no ceiling). The ceiling
        /// applies to the rate, so it is enforced by trimming each increment's payout.</summary>
        public static decimal MaxWealthPerYearPerColony = 0m;

        /// <summary>DIM_WealthUse ID of the new income category. Aurora 3.3.1's own categories run 1-55, and other mods claim IDs
        /// of their own (Terrain Modification uses 61, and the 2.7.1 version of this mod used 60), so this one is well clear of all of them.
        /// It is stored in the wealth ledger of saved games: don't change it once you have income recorded.</summary>
        public const int WealthUseId = 5400;
        public const string WealthUseName = "Excess Factory Production";

        /// <summary>Sort position on the Wealth screen (income rows run 1 to ~38; Worker Taxes is 2.0 and
        /// Financial Centres 2.5, so 2.6 puts it right after them).</summary>
        public const double WealthUseDisplayOrder = 2.6;

        internal static AuroraPatch.Patch Owner;
        private static bool _loggedError;

        // Wealth paid since the last monthly ledger entry, per race.
        private static readonly Dictionary<global::aj, decimal> Pending = new Dictionary<global::aj, decimal>();

        // ------------------------------------------------------------------ anchors (obfuscated names live here)

        private const BindingFlags AllDeclared = BindingFlags.Instance | BindingFlags.Static |
                                                 BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>Counts how often a method's ORIGINAL IL uses <paramref name="opcode"/> with <paramref name="member"/> as its operand.</summary>
        internal static int CountReferences(MethodBase method, System.Reflection.Emit.OpCode opcode, MemberInfo member)
        {
            MethodBody body = method == null ? null : method.GetMethodBody();
            byte[] il = body == null ? null : body.GetILAsByteArray();
            if (il == null || member == null) return 0;
            byte op = (byte)opcode.Value;
            int token = member.MetadataToken;
            int count = 0;
            for (int i = 0; i + 4 < il.Length; i++)
            {
                if (il[i] == op && BitConverter.ToInt32(il, i + 1) == token) count++;
            }
            return count;
        }

        /// <summary>i7.ew(decimal): the per-population per-increment update. Verified by what it calls: the production
        /// routine i7.e0(decimal, i7) exactly once.</summary>
        internal static MethodInfo FindIncrementUpdate()
        {
            MethodInfo candidate = AccessTools.Method(typeof(global::i7), "ew", new[] { typeof(decimal) });
            MethodInfo production = AccessTools.Method(typeof(global::i7), "e0", new[] { typeof(decimal), typeof(global::i7) });
            if (candidate == null || production == null || candidate.ReturnType != typeof(void)) return null;
            return CountReferences(candidate, System.Reflection.Emit.OpCodes.Call, production) == 1 ? candidate : null;
        }

        /// <summary>a3.oj(): the parameterless a3 method that credits wealth (aj.ck(decimal, jb)) exactly twice.</summary>
        internal static MethodInfo FindPeriodicWealthRoutine()
        {
            MethodInfo credit = AccessTools.Method(typeof(global::aj), "ck", new[] { typeof(decimal), typeof(global::jb) });
            if (credit == null) return null;

            MethodInfo found = null;
            foreach (MethodInfo m in typeof(global::a3).GetMethods(AllDeclared))
            {
                if (m.IsStatic || m.ReturnType != typeof(void) || m.GetParameters().Length != 0) continue;
                if (CountReferences(m, System.Reflection.Emit.OpCodes.Callvirt, credit) != 2) continue;
                if (found != null) return null; // ambiguous
                found = m;
            }
            return found;
        }

        // ------------------------------------------------------------------ wealth category

        internal static void InstallWealthCategory()
        {
            string dbPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AuroraDB.db");
            if (!System.IO.File.Exists(dbPath))
            {
                Owner.LogError("[IdleConstructionWealth] AuroraDB.db not found at " + dbPath +
                               ". The wealth category was not created.");
                return;
            }
            try
            {
                using (var conn = new System.Data.SQLite.SQLiteConnection("Data Source=" + dbPath + ";Version=3;"))
                {
                    conn.Open();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "INSERT OR REPLACE INTO DIM_WealthUse (WealthUseID, Description, Income, DisplayOrder) " +
                                          "VALUES (@id, @name, 1, @order);";
                        cmd.Parameters.AddWithValue("@id", WealthUseId);
                        cmd.Parameters.AddWithValue("@name", WealthUseName);
                        cmd.Parameters.AddWithValue("@order", WealthUseDisplayOrder);
                        cmd.ExecuteNonQuery();
                    }
                }
                Owner.LogInfo("[IdleConstructionWealth] Wealth category '" + WealthUseName + "' (ID " + WealthUseId + ") ready.");
            }
            catch (Exception e)
            {
                Owner.LogError("[IdleConstructionWealth] Could not write DIM_WealthUse: " + e);
            }
        }

        // ------------------------------------------------------------------ monthly ledger entry

        /// <summary>After Aurora's monthly wealth pass, add one ledger entry per race for the
        /// wealth we paid out since the previous pass. The balance was already credited
        /// (immediately, in the colony update), so this only records it, exactly like the entries
        /// aj.ck(amount, category) creates but without crediting a second time.</summary>
        public static void MonthlyPostfix(global::a3 __instance)
        {
            try
            {
                if (Pending.Count == 0) return;

                global::jb use;
                if (__instance.c1 == null || !__instance.c1.TryGetValue((global::es)WealthUseId, out use) || use == null)
                {
                    if (!_loggedError && Owner != null)
                    {
                        _loggedError = true;
                        Owner.LogError("[IdleConstructionWealth] Wealth category " + WealthUseId +
                                       " is not loaded, so income can't be itemised. Restart Aurora once " +
                                       "(the category is written to the database at launch) and load the game again.");
                    }
                    Pending.Clear();
                    return;
                }

                foreach (KeyValuePair<global::aj, decimal> kv in Pending)
                {
                    if (kv.Value <= 0m || kv.Key == null) continue;
                    var entry = new global::jc();
                    entry.a = use;                 // category
                    entry.b = kv.Key;              // race
                    entry.c = kv.Value;            // amount (positive; the category's Income flag says it is income)
                    entry.d = __instance.g1;       // game time
                    kv.Key.f8.Add(entry);
                }
                Pending.Clear();
            }
            catch (Exception e)
            {
                if (!_loggedError && Owner != null)
                {
                    _loggedError = true;
                    Owner.LogError("[IdleConstructionWealth] Monthly postfix threw (logged once): " + e);
                }
            }
        }

        // ------------------------------------------------------------------ the hook

        // From the disassembly of Aurora C# 3.3.1 (2.7.1 names in brackets):
        //   i7.db [h1.c3] = the colony's annual construction capacity in build points.
        //   i7.c          = Dictionary<int, jh> [ib] of the colony's production projects.
        //   jh.n          = AuroraProductionCategory: Construction(0), Ordnance(1), Fighter(2). In 3.3.1 the CATEGORY
        //                   (not the project type) selects the capacity pool: the production routine i7.e0(decimal, i7)
        //                   switches on jh.n and draws db (0), dc (1) or dd (2). Every project in category Construction
        //                   is paid from db, whatever its type (Construction, Components, SpaceStation and the newer
        //                   Engineering/Ordnance/GroundUnit project types), so counting by category stays right when
        //                   Aurora adds project types.
        //   jh.u          = the percentage of that capacity the project is allocated.
        //   jh.q == 0 && !jh.v = an active project (not queued behind another, not paused): the same filter as the
        //                   Where() lambda at the top of i7.e0. (2.7.1: ib.p == 0 && !ib.u.)
        //   aj.as         = the race's wealth (FCT_Race.WealthPoints); i7.l is the colony's race. "as" is a C# keyword,
        //                   hence @as below.
        // Aurora itself spends  db * increment * (jh.u / 100)  on each project, so the capacity nobody claimed is
        //  db * increment * (100 - sum of jh.u) / 100.

        public static void Postfix(global::i7 __instance, decimal __0)
        {
            try
            {
                global::i7 pop = __instance;
                if (pop == null || __0 <= 0m) return;

                decimal annualCapacity = pop.db;
                if (annualCapacity <= 0m) return;

                global::aj race = pop.l;
                if (race == null) return;

                decimal allocated = 0m;
                if (pop.c != null)
                {
                    foreach (global::jh project in pop.c.Values)
                    {
                        if (project == null || project.q != 0 || project.v) continue;
                        if (project.n == AuroraProductionCategory.Construction)
                            allocated += project.u;
                    }
                }

                decimal idlePercent = 100m - allocated;
                if (idlePercent <= 0m || idlePercent < MinIdlePercent) return;

                decimal idleBP = annualCapacity * __0 * (idlePercent / 100m);
                decimal wealth = idleBP * WealthPerIdleBP;

                if (MaxWealthPerYearPerColony > 0m)
                {
                    decimal ceilingThisIncrement = MaxWealthPerYearPerColony * __0;
                    if (wealth > ceilingThisIncrement) wealth = ceilingThisIncrement;
                }

                if (wealth > 0m)
                {
                    race.@as += wealth;      // paid immediately, so nothing is lost on save/reload
                    decimal already;
                    Pending.TryGetValue(race, out already);
                    Pending[race] = already + wealth;   // itemised in the next monthly ledger entry
                }
            }
            catch (Exception e)
            {
                if (!_loggedError && Owner != null)
                {
                    _loggedError = true;
                    Owner.LogError("[IdleConstructionWealth] Postfix threw (logged once): " + e);
                }
            }
        }
    }
}
