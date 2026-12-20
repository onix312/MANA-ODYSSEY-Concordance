using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    public enum ConcordanceStorageMode
    {
        Disabled = 0,
        Provider = 1,
        Receiver = 2,
        Buffer = 3,
        Balanced = 4
    }

    public enum ConcordanceStoragePriority
    {
        Low = 1,
        Normal = 2,
        Important = 3,
        Preferred = 4,
        Critical = 5
    }

    public class CompProperties_ConcordanceStorage : CompProperties
    {
        public string kind = "Tether";
        public float radius = 6f;
        public bool hideContraband = false;
        public bool haltRot = false;
        public bool repairGear = false;
        public bool pullResources = false;
        public bool chargeMana = false;
        public bool recycleJunk = false;
        public bool crossMapCapable = false;
        public bool studyAura = false;
        public float studyXpPerRare = 35f;
        public float repairHpPerRare = 2f;
        public float manaChargePerCrystal = 1.5f;

        public CompProperties_ConcordanceStorage()
        {
            compClass = typeof(CompConcordanceStorage);
        }
    }

    public class CompConcordanceStorage : ThingComp
    {
        public CompProperties_ConcordanceStorage Props => (CompProperties_ConcordanceStorage)props;

        public int channel = 1;
        public ConcordanceStorageMode mode = ConcordanceStorageMode.Balanced;
        public ConcordanceStoragePriority prio = ConcordanceStoragePriority.Normal;
        public bool allowCrossMap = false;
        public float condenseBuffer = 0f;

        private static readonly HashSet<string> ContrabandDefNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MOC_Tome_Forbidden",
            "MOC_BlackInjector",
            "MOC_FakeLicense",
            "MOC_AwakeningSyringe",
            "MOC_UnstableCrystal"
        };

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            GameComponent_ConcordanceStorageNet.Self?.Register(this);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref channel, "moc_st_channel", 1);
            Scribe_Values.Look(ref mode, "moc_st_mode", ConcordanceStorageMode.Balanced);
            Scribe_Values.Look(ref prio, "moc_st_prio", ConcordanceStoragePriority.Normal);
            Scribe_Values.Look(ref allowCrossMap, "moc_st_crossMap", false);
            Scribe_Values.Look(ref condenseBuffer, "moc_st_condenseBuf", 0f);
        }

        public Building_Storage StorageBuilding => parent as Building_Storage;

        public List<Thing> GetHeldThings()
        {
            Building_Storage bs = StorageBuilding;
            if (bs == null || !parent.Spawned) return new List<Thing>();
            SlotGroup sg = bs.GetSlotGroup();
            if (sg == null) return new List<Thing>();
            return sg.HeldThings.Where(t => t != null && t.Spawned && !t.Destroyed).ToList();
        }

        public int MaxCapacityStacks()
        {
            int cells = parent.OccupiedRect().Area;
            int perCell = parent.def?.building?.maxItemsInCell ?? 1;
            return Mathf.Max(1, cells * perCell);
        }

        public bool CanAcceptThing(Thing t)
        {
            if (t == null || t.Destroyed) return false;
            Building_Storage bs = StorageBuilding;
            if (bs == null) return false;
            StorageSettings st = bs.GetStoreSettings();
            if (st == null || !st.AllowedToAccept(t)) return false;

            List<Thing> held = GetHeldThings();
            if (held.Any(h => h.CanStackWith(t) && h.stackCount < h.def.stackLimit))
                return true;

            return held.Count < MaxCapacityStacks();
        }

        public bool HasFreeCellForNewStack(out IntVec3 cell)
        {
            cell = parent.Position;
            Map map = parent.Map;
            if (map == null) return false;
            int perCell = parent.def?.building?.maxItemsInCell ?? 1;
            foreach (IntVec3 c in parent.OccupiedRect())
            {
                if (!c.InBounds(map)) continue;
                int count = c.GetThingList(map).Count(x => x.def.category == ThingCategory.Item);
                if (count < perCell)
                {
                    cell = c;
                    return true;
                }
            }
            return false;
        }

        public int CountHiddenContraband()
        {
            if (!Props.hideContraband) return 0;
            int total = 0;
            foreach (Thing t in GetHeldThings())
            {
                if (IsContraband(t)) total += t.stackCount;
            }
            return total;
        }

        public static bool IsContraband(Thing t)
        {
            if (t?.def == null) return false;
            if (ContrabandDefNames.Contains(t.def.defName)) return true;
            return t.def.defName.IndexOf("Forbidden", StringComparison.OrdinalIgnoreCase) >= 0
                || t.def.defName.IndexOf("Contraband", StringComparison.OrdinalIgnoreCase) >= 0
                || t.def.defName.IndexOf("BlackInjector", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Map == null) return;

            List<Thing> held = GetHeldThings();

            // 1. Zero-power Chrono-Sarcophagus / Alchemy rack rot prevention
            if (Props.haltRot)
            {
                foreach (Thing t in held)
                {
                    CompRottable rot = t.TryGetComp<CompRottable>();
                    if (rot != null && rot.RotProgress > 0f)
                        rot.RotProgress = 0f;
                }
            }

            // 2. Rune Armory Rack: slowly repairs stored weapons & apparel
            if (Props.repairGear)
            {
                int heal = Mathf.Max(1, Mathf.RoundToInt(Props.repairHpPerRare));
                foreach (Thing t in held)
                {
                    if (!t.def.useHitPoints || t.HitPoints >= t.MaxHitPoints) continue;
                    if (t.def.IsWeapon || t.def.IsApparel)
                        t.HitPoints = Mathf.Min(t.MaxHitPoints, t.HitPoints + heal);
                }
            }

            // 3. Gravity/Magnetic Pallet: pulls nearby loose raw resources onto open cells
            if (Props.pullResources && held.Count < MaxCapacityStacks())
            {
                int pulled = 0;
                foreach (Thing loose in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius, true).ToList())
                {
                    if (pulled >= 2) break;
                    if (loose == null || loose.Destroyed || !loose.Spawned) continue;
                    if (loose.def.category != ThingCategory.Item) continue;
                    if (loose.IsForbidden(Faction.OfPlayer)) continue;
                    if (parent.OccupiedRect().Contains(loose.Position)) continue;
                    if (!CanAcceptThing(loose)) continue;
                    if (loose.Position.GetSlotGroup(parent.Map)?.parent is Building_Storage otherBs && otherBs != StorageBuilding)
                        continue;

                    if (TryInsertThing(loose))
                    {
                        pulled++;
                        FleckMaker.ThrowLightningGlow(parent.DrawPos, parent.Map, 0.7f);
                    }
                }
            }

            // 4. Crystal Reliquary: charges nearby Mana Batteries & nearby mages proportionally to stored crystals
            if (Props.chargeMana)
            {
                int crystalStacks = held.Count(t =>
                    t.def.defName.StartsWith("MO_ManaCrystal", StringComparison.OrdinalIgnoreCase)
                    || t.def.defName.IndexOf("Crystal", StringComparison.OrdinalIgnoreCase) >= 0);
                if (crystalStacks > 0)
                {
                    float energy = Mathf.Min(18f, crystalStacks * Props.manaChargePerCrystal);
                    foreach (Thing near in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius, true))
                    {
                        CompManaBattery bat = near.TryGetComp<CompManaBattery>();
                        if (bat != null && bat.storedMana < bat.Props.maxStoredMana)
                        {
                            bat.storedMana = Mathf.Min(bat.Props.maxStoredMana, bat.storedMana + energy);
                        }
                    }
                    foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
                    {
                        if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                        CompManaCast mc = p.TryGetComp<CompManaCast>();
                        if (mc != null && mc.MaxMana > 0f && mc.Mana < mc.MaxMana)
                            mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + energy * 0.6f));
                    }
                }
            }

            // 5. Scroll & Technique Cabinet: subtle Intellectual XP trickle to nearby readers/researchers
            if (Props.studyAura)
            {
                int books = held.Count(t =>
                    t.def.defName == "MO_Grimoire"
                    || (t.def.thingCategories != null && t.def.thingCategories.Any(c =>
                        c.defName == "MO_Grimoires" || c.defName == "Books"))
                    || t.def.defName.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) >= 0
                    || t.def.defName.IndexOf("Tome", StringComparison.OrdinalIgnoreCase) >= 0);
                if (books > 0)
                {
                    float xp = Props.studyXpPerRare * Mathf.Clamp(books * 0.25f, 0.5f, 2.5f);
                    foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
                    {
                        if (p.Position.DistanceTo(parent.Position) <= Props.radius && !p.Downed)
                            p.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(xp, true);
                    }
                }
            }

            // 6. Steam Condenser Bin: converts stored junk/tainted/rotted things into Mana Battery charge or crystal
            if (Props.recycleJunk && held.Count > 0)
            {
                Thing junk = held.FirstOrDefault(t =>
                    (t.TryGetComp<CompRottable>()?.Stage == RotStage.Rotting)
                    || (t is Apparel ap && ap.WornByCorpse)
                    || (t.def.useHitPoints && t.MaxHitPoints > 0 && (float)t.HitPoints / t.MaxHitPoints < 0.35f)
                    || t.def.BaseMarketValue <= 4f);
                if (junk != null)
                {
                    float value = Mathf.Max(8f, Mathf.Min(35f, junk.def.BaseMarketValue * 1.2f + 10f));
                    if (junk.stackCount > 1) junk.SplitOff(1).Destroy(DestroyMode.Vanish);
                    else junk.Destroy(DestroyMode.Vanish);

                    CompManaBattery bat = GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius + 4f, true)
                        .Select(x => x.TryGetComp<CompManaBattery>())
                        .FirstOrDefault(b => b != null && b.storedMana < b.Props.maxStoredMana);
                    if (bat != null)
                    {
                        bat.storedMana = Mathf.Min(bat.Props.maxStoredMana, bat.storedMana + value);
                    }
                    else
                    {
                        condenseBuffer += value;
                        if (condenseBuffer >= 100f)
                        {
                            condenseBuffer -= 100f;
                            ThingDef crystalDef = DefDatabase<ThingDef>.GetNamedSilentFail("MO_ManaCrystal");
                            if (crystalDef != null)
                            {
                                Thing cr = ThingMaker.MakeThing(crystalDef);
                                GenPlace.TryPlaceThing(cr, parent.Position, parent.Map, ThingPlaceMode.Near);
                                Messages.Message("MOC_Msg_CondenserCrystal".Translate(), parent, MessageTypeDefOf.PositiveEvent, false);
                            }
                        }
                    }
                    FleckMaker.ThrowSmoke(parent.DrawPos, parent.Map, 1.0f);
                }
            }
        }

        public bool TryInsertThing(Thing item)
        {
            if (item == null || item.Destroyed || !parent.Spawned || parent.Map == null) return false;
            Building_Storage bs = StorageBuilding;
            if (bs == null) return false;

            // 1. Try absorbing into existing matching stacks inside this storage
            foreach (Thing existing in GetHeldThings())
            {
                if (existing.CanStackWith(item) && existing.stackCount < existing.def.stackLimit)
                {
                    if (existing.TryAbsorbStack(item, true))
                        return true;
                }
            }

            // 2. Otherwise move stack into a free cell inside this storage
            if (!HasFreeCellForNewStack(out IntVec3 dest)) return false;
            bool wasSpawned = item.Spawned;
            if (wasSpawned) item.DeSpawn(DestroyMode.Vanish);
            GenSpawn.Spawn(item, dest, parent.Map);
            return true;
        }

        public void EquipBestKitFor(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map != parent.Map) return;
            List<Thing> held = GetHeldThings();
            Thing bestWeapon = held
                .Where(t => t.def.IsWeapon && t.TryGetComp<CompEquippable>() != null)
                .OrderByDescending(t => t.def.BaseMarketValue + t.HitPoints)
                .FirstOrDefault();
            if (bestWeapon != null && pawn.equipment != null)
            {
                if (pawn.equipment.Primary != null)
                    pawn.equipment.TryDropEquipment(pawn.equipment.Primary, out _, pawn.Position, false);
                bestWeapon.DeSpawn(DestroyMode.Vanish);
                pawn.equipment.AddEquipment((ThingWithComps)bestWeapon);
            }

            int equippedApparel = 0;
            foreach (Apparel ap in held.OfType<Apparel>().OrderByDescending(a => a.def.BaseMarketValue).ToList())
            {
                if (equippedApparel >= 3) break;
                if (pawn.apparel == null) break;
                if (pawn.apparel.CanWearWithoutDroppingAnything(ap.def))
                {
                    ap.DeSpawn(DestroyMode.Vanish);
                    pawn.apparel.Wear(ap, false);
                    equippedApparel++;
                }
            }
            Messages.Message("MOC_Msg_KitEquipped".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        public override string CompInspectStringExtra()
        {
            string chName = GameComponent_ConcordanceStorageNet.Self?.GetChannelName(channel) ?? $"#{channel}";
            string baseStr = "MOC_Inspect_LinkedStorage".Translate(
                chName,
                mode.ToString(),
                prio.ToString(),
                GetHeldThings().Count,
                MaxCapacityStacks());
            if (Props.crossMapCapable && allowCrossMap)
                baseStr += "\n" + "MOC_Inspect_CrossMapOn".Translate();
            if (Props.hideContraband)
                baseStr += "\n" + "MOC_Inspect_StealthStash".Translate(CountHiddenContraband());
            if (Props.recycleJunk)
                baseStr += "\n" + "MOC_Inspect_CondenserBuf".Translate(condenseBuffer.ToString("0"));
            if (Props.haltRot)
                baseStr += "\n" + "MOC_Inspect_ZeroPowerStasis".Translate();
            return baseStr;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            Texture2D icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/ManaCrafting/MO_ManaCrystal", false) ?? BaseContent.BadTex;

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_OpenStorageNet".Translate(),
                defaultDesc = "MOC_Gizmo_OpenStorageNet_Desc".Translate(),
                icon = icon,
                action = () => Find.WindowStack.Add(new Dialog_ConcordanceStorageNet(this))
            };

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_StorageChannel".Translate(channel),
                defaultDesc = "MOC_Gizmo_StorageChannel_Desc".Translate(),
                icon = icon,
                action = () => channel = (channel % 8) + 1
            };

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_StorageMode".Translate(mode.ToString()),
                defaultDesc = "MOC_Gizmo_StorageMode_Desc".Translate(),
                icon = icon,
                action = () => mode = (ConcordanceStorageMode)(((int)mode + 1) % 5)
            };

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_StoragePrio".Translate(prio.ToString()),
                defaultDesc = "MOC_Gizmo_StoragePrio_Desc".Translate(),
                icon = icon,
                action = () => prio = prio == ConcordanceStoragePriority.Critical
                    ? ConcordanceStoragePriority.Low
                    : (ConcordanceStoragePriority)((int)prio + 1)
            };

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_StorageSyncNow".Translate(),
                defaultDesc = "MOC_Gizmo_StorageSyncNow_Desc".Translate(),
                icon = icon,
                action = () =>
                {
                    int moved = GameComponent_ConcordanceStorageNet.Self?.RunSyncPulse(true) ?? 0;
                    Messages.Message("MOC_Msg_StorageSynced".Translate(moved), parent, MessageTypeDefOf.NeutralEvent, false);
                }
            };

            if (Props.crossMapCapable)
            {
                yield return new Command_Toggle
                {
                    defaultLabel = "MOC_Gizmo_CrossMap".Translate(),
                    defaultDesc = "MOC_Gizmo_CrossMap_Desc".Translate(),
                    icon = icon,
                    isActive = () => allowCrossMap,
                    toggleAction = () => allowCrossMap = !allowCrossMap
                };
            }

            if (Props.repairGear)
            {
                yield return new Command_Action
                {
                    defaultLabel = "MOC_Gizmo_EquipKit".Translate(),
                    defaultDesc = "MOC_Gizmo_EquipKit_Desc".Translate(),
                    icon = icon,
                    action = () =>
                    {
                        Pawn p = Find.Selector.SingleSelectedThing as Pawn;
                        if (p == null || !p.IsColonist || p.Map != parent.Map)
                            p = parent.Map?.mapPawns?.FreeColonistsSpawned?.OrderBy(c => c.Position.DistanceTo(parent.Position)).FirstOrDefault();
                        if (p != null) EquipBestKitFor(p);
                    }
                };
            }
        }
    }

    public class SavedGearLoadout : IExposable
    {
        public int pawnId;
        public List<int> civilianIds = new List<int>();
        public List<int> combatIds = new List<int>();
        public bool combatActive = false;

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", -1);
            Scribe_Collections.Look(ref civilianIds, "civilianIds", LookMode.Value);
            Scribe_Collections.Look(ref combatIds, "combatIds", LookMode.Value);
            Scribe_Values.Look(ref combatActive, "combatActive", false);
        }
    }

    public class GameComponent_ConcordanceStorageNet : GameComponent
    {
        public static GameComponent_ConcordanceStorageNet Self => Current.Game?.GetComponent<GameComponent_ConcordanceStorageNet>();

        private readonly List<CompConcordanceStorage> registered = new List<CompConcordanceStorage>();
        public Dictionary<int, string> channelNames = new Dictionary<int, string>();
        public List<SavedGearLoadout> loadouts = new List<SavedGearLoadout>();
        public int totalTransfers = 0;
        private int nextSyncTick = 0;

        public GameComponent_ConcordanceStorageNet(Game game) { }

        public void Register(CompConcordanceStorage comp)
        {
            if (comp != null && !registered.Contains(comp)) registered.Add(comp);
        }

        public void Unregister(CompConcordanceStorage comp)
        {
            registered.Remove(comp);
        }

        public List<CompConcordanceStorage> ActiveStorages()
        {
            registered.RemoveAll(c => c == null || c.parent == null || c.parent.Destroyed || !c.parent.Spawned);
            return registered;
        }

        public string GetChannelName(int ch)
        {
            if (channelNames != null && channelNames.TryGetValue(ch, out string s) && !string.IsNullOrEmpty(s))
                return s;
            return $"CH-{ch}";
        }

        public void SetChannelName(int ch, string name)
        {
            if (channelNames == null) channelNames = new Dictionary<int, string>();
            channelNames[ch] = string.IsNullOrWhiteSpace(name) ? $"CH-{ch}" : name.Trim();
        }

        public bool HasActiveMirageStash(Map map)
        {
            if (map == null) return false;
            return ActiveStorages().Any(s => s.parent.Map == map && s.Props.hideContraband);
        }

        public int CountHiddenContraband(Map map)
        {
            if (map == null) return 0;
            return ActiveStorages().Where(s => s.parent.Map == map && s.Props.hideContraband).Sum(s => s.CountHiddenContraband());
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now < nextSyncTick) return;
            nextSyncTick = now + 300; // ~5 seconds
            RunSyncPulse(false);
        }

        public int RunSyncPulse(bool manual)
        {
            List<CompConcordanceStorage> all = ActiveStorages()
                .Where(s => s.mode != ConcordanceStorageMode.Disabled)
                .ToList();
            if (all.Count < 2) return 0;

            int maxMoves = manual ? 32 : 6;
            int moved = 0;

            for (int ch = 1; ch <= 8 && moved < maxMoves; ch++)
            {
                List<CompConcordanceStorage> group = all.Where(s => s.channel == ch).ToList();
                if (group.Count < 2) continue;

                List<CompConcordanceStorage> receivers = group
                    .Where(s => s.mode == ConcordanceStorageMode.Receiver || s.mode == ConcordanceStorageMode.Balanced || s.mode == ConcordanceStorageMode.Buffer)
                    .OrderByDescending(s => (int)s.prio)
                    .ToList();

                List<CompConcordanceStorage> providers = group
                    .Where(s => s.mode == ConcordanceStorageMode.Provider || s.mode == ConcordanceStorageMode.Balanced)
                    .OrderBy(s => (int)s.prio)
                    .ToList();

                foreach (CompConcordanceStorage recv in receivers)
                {
                    if (moved >= maxMoves) break;
                    foreach (CompConcordanceStorage prov in providers)
                    {
                        if (moved >= maxMoves) break;
                        if (prov == recv) continue;
                        if (prov.mode == ConcordanceStorageMode.Balanced && recv.mode == ConcordanceStorageMode.Balanced && (int)recv.prio <= (int)prov.prio)
                            continue;

                        bool crossMap = prov.parent.Map != recv.parent.Map;
                        if (crossMap && (!prov.Props.crossMapCapable || !recv.Props.crossMapCapable || !prov.allowCrossMap || !recv.allowCrossMap))
                            continue;

                        foreach (Thing item in prov.GetHeldThings())
                        {
                            if (moved >= maxMoves) break;
                            if (item.IsForbidden(Faction.OfPlayer)) continue;
                            if (!recv.CanAcceptThing(item)) continue;

                            if (crossMap && !TryConsumeTetherMana(prov.parent.Map, 2f))
                                continue;

                            if (recv.TryInsertThing(item))
                            {
                                moved++;
                                totalTransfers++;
                                if (recv.parent.Map != null)
                                    FleckMaker.ThrowLightningGlow(recv.parent.DrawPos, recv.parent.Map, 0.75f);
                            }
                        }
                    }
                }
            }
            return moved;
        }

        private bool TryConsumeTetherMana(Map map, float amount)
        {
            if (map == null) return false;
            ResearchProjectDef synth = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("MOC_ConcordantSynthesis");
            if (synth != null && synth.IsFinished) return true;
            foreach (CompConcordanceStorage s in ActiveStorages())
            {
                if (s.parent.Map != map) continue;
                CompManaBattery bat = GenRadial.RadialDistinctThingsAround(s.parent.Position, map, 10f, true)
                    .Select(t => t.TryGetComp<CompManaBattery>())
                    .FirstOrDefault(b => b != null && b.storedMana >= amount);
                if (bat != null)
                {
                    bat.storedMana -= amount;
                    return true;
                }
            }
            return true; // Allow gentle baseline transfer even without battery nearby
        }

        public List<(CompConcordanceStorage storage, Thing thing)> SearchNetwork(string query)
        {
            string q = (query ?? "").Trim().ToLowerInvariant();
            var res = new List<(CompConcordanceStorage, Thing)>();
            foreach (CompConcordanceStorage s in ActiveStorages())
            {
                foreach (Thing t in s.GetHeldThings())
                {
                    if (string.IsNullOrEmpty(q)
                        || (t.LabelCap.ToString().ToLowerInvariant().Contains(q))
                        || (t.def.defName.ToLowerInvariant().Contains(q)))
                    {
                        res.Add((s, t));
                    }
                }
            }
            return res;
        }

        public SavedGearLoadout GetOrCreateLoadout(Pawn p)
        {
            if (loadouts == null) loadouts = new List<SavedGearLoadout>();
            SavedGearLoadout l = loadouts.FirstOrDefault(x => x.pawnId == p.thingIDNumber);
            if (l == null)
            {
                l = new SavedGearLoadout { pawnId = p.thingIDNumber };
                loadouts.Add(l);
            }
            return l;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref channelNames, "moc_st_channelNames", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref loadouts, "moc_st_loadouts", LookMode.Deep);
            Scribe_Values.Look(ref totalTransfers, "moc_st_totalTransfers", 0);
            if (channelNames == null) channelNames = new Dictionary<int, string>();
            if (loadouts == null) loadouts = new List<SavedGearLoadout>();
        }
    }

    public class Dialog_ConcordanceStorageNet : Window
    {
        private readonly CompConcordanceStorage focus;
        private int tab = 0;
        private string search = "";
        private Vector2 scroll;

        public override Vector2 InitialSize => new Vector2(880f, 580f);

        public Dialog_ConcordanceStorageNet(CompConcordanceStorage focus = null)
        {
            this.focus = focus;
            doCloseX = true;
            draggable = true;
            resizeable = true;
            absorbInputAroundWindow = false;
            forcePause = false;
        }

        public override void DoWindowContents(Rect inRect)
        {
            GameComponent_ConcordanceStorageNet net = GameComponent_ConcordanceStorageNet.Self;
            if (net == null) return;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, 520f, 32f), "MOC_StorageUI_Title".Translate());
            Text.Font = GameFont.Small;

            if (Widgets.ButtonText(new Rect(inRect.xMax - 200f, inRect.y, 196f, 28f), "MOC_Gizmo_StorageSyncNow".Translate()))
            {
                int moved = net.RunSyncPulse(true);
                Messages.Message("MOC_Msg_StorageSynced".Translate(moved), MessageTypeDefOf.NeutralEvent, false);
            }

            string[] tabs =
            {
                "MOC_StorageUI_TabNetwork".Translate(),
                "MOC_StorageUI_TabSearch".Translate(),
                "MOC_StorageUI_TabChannels".Translate()
            };
            float tw = (inRect.width - 8f) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                GUI.color = tab == i ? new Color(0.95f, 0.85f, 0.45f) : Color.white;
                if (Widgets.ButtonText(new Rect(inRect.x + i * tw, inRect.y + 38f, tw - 4f, 28f), tabs[i]))
                {
                    tab = i;
                    scroll = Vector2.zero;
                }
                GUI.color = Color.white;
            }

            Rect body = new Rect(inRect.x, inRect.y + 74f, inRect.width, inRect.height - 104f);
            Widgets.DrawLineHorizontal(body.x, body.y - 4f, body.width);

            switch (tab)
            {
                case 0: DrawNetworkTab(body, net); break;
                case 1: DrawSearchTab(body, net); break;
                case 2: DrawChannelsTab(body, net); break;
            }

            Widgets.Label(new Rect(inRect.x, inRect.yMax - 24f, inRect.width, 22f),
                "MOC_StorageUI_Footer".Translate(net.ActiveStorages().Count, net.totalTransfers));
        }

        private void DrawNetworkTab(Rect body, GameComponent_ConcordanceStorageNet net)
        {
            List<CompConcordanceStorage> list = net.ActiveStorages()
                .OrderBy(s => s.channel)
                .ThenByDescending(s => (int)s.prio)
                .ToList();

            Rect view = new Rect(0f, 0f, body.width - 18f, Mathf.Max(body.height, list.Count * 36f + 8f));
            Widgets.BeginScrollView(body, ref scroll, view);
            float y = 4f;
            foreach (CompConcordanceStorage s in list)
            {
                Rect row = new Rect(0f, y, view.width, 32f);
                if (s == focus) Widgets.DrawHighlightSelected(row);
                else Widgets.DrawAltRect(row);

                string tag = s.parent.Map == Find.CurrentMap ? "" : " [Other Map]";
                string perks = "";
                if (s.Props.haltRot) perks += " [No-Rot]";
                if (s.Props.hideContraband) perks += " [Stealth]";
                if (s.Props.repairGear) perks += " [Repair]";
                if (s.Props.crossMapCapable) perks += s.allowCrossMap ? " [Cross-Map]" : " [Local]";
                if (s.Props.recycleJunk) perks += " [Condenser]";

                Widgets.Label(new Rect(8f, y + 6f, 355f, 24f),
                    $"{s.parent.LabelCap}{tag} ({s.GetHeldThings().Count}/{s.MaxCapacityStacks()}){perks}");

                if (Widgets.ButtonText(new Rect(368f, y + 3f, 96f, 26f), net.GetChannelName(s.channel)))
                    s.channel = (s.channel % 8) + 1;

                if (Widgets.ButtonText(new Rect(470f, y + 3f, 96f, 26f), s.mode.ToString()))
                    s.mode = (ConcordanceStorageMode)(((int)s.mode + 1) % 5);

                if (Widgets.ButtonText(new Rect(572f, y + 3f, 92f, 26f), s.prio.ToString()))
                    s.prio = s.prio == ConcordanceStoragePriority.Critical ? ConcordanceStoragePriority.Low : (ConcordanceStoragePriority)((int)s.prio + 1);

                if (Widgets.ButtonText(new Rect(670f, y + 3f, 110f, 26f), "MOC_Tab_Jump".Translate()))
                    CameraJumper.TryJumpAndSelect(s.parent);

                y += 36f;
            }
            Widgets.EndScrollView();
        }

        private void DrawSearchTab(Rect body, GameComponent_ConcordanceStorageNet net)
        {
            Widgets.Label(new Rect(body.x, body.y, 80f, 26f), "MOC_StorageUI_Search".Translate());
            search = Widgets.TextField(new Rect(body.x + 84f, body.y, 340f, 26f), search);

            var hits = net.SearchNetwork(search).Take(160).ToList();
            Rect listRect = new Rect(body.x, body.y + 34f, body.width, body.height - 34f);
            Rect view = new Rect(0f, 0f, listRect.width - 18f, Mathf.Max(listRect.height, hits.Count * 32f + 8f));
            Widgets.BeginScrollView(listRect, ref scroll, view);
            float y = 4f;
            foreach (var (st, item) in hits)
            {
                Widgets.DrawAltRect(new Rect(0f, y, view.width, 28f));
                Widgets.Label(new Rect(8f, y + 4f, 430f, 24f),
                    $"{item.LabelCap} x{item.stackCount}  —  {st.parent.LabelCap} [{net.GetChannelName(st.channel)}]");

                if (Widgets.ButtonText(new Rect(450f, y + 2f, 110f, 24f), "MOC_Tab_Jump".Translate()))
                    CameraJumper.TryJumpAndSelect(item);

                if (Widgets.ButtonText(new Rect(568f, y + 2f, 190f, 24f), "MOC_StorageUI_PullToColonist".Translate()))
                {
                    Pawn p = Find.Selector.SingleSelectedThing as Pawn;
                    if (p == null || !p.IsColonist || p.Map == null)
                        p = Find.CurrentMap?.mapPawns?.FreeColonistsSpawned?.FirstOrDefault();
                    if (p != null && p.Map != null)
                    {
                        bool crossMap = item.Map != p.Map;
                        if (crossMap && (!st.Props.crossMapCapable || !st.allowCrossMap))
                        {
                            Messages.Message("MOC_Msg_NeedCrossMapTether".Translate(), MessageTypeDefOf.RejectInput, false);
                        }
                        else
                        {
                            if (item.Spawned) item.DeSpawn(DestroyMode.Vanish);
                            GenPlace.TryPlaceThing(item, p.Position, p.Map, ThingPlaceMode.Near);
                            net.totalTransfers++;
                            FleckMaker.ThrowLightningGlow(p.DrawPos, p.Map, 0.9f);
                        }
                    }
                }
                y += 32f;
            }
            Widgets.EndScrollView();
        }

        private void DrawChannelsTab(Rect body, GameComponent_ConcordanceStorageNet net)
        {
            float y = body.y + 8f;
            for (int ch = 1; ch <= 8; ch++)
            {
                int count = net.ActiveStorages().Count(s => s.channel == ch);
                Widgets.Label(new Rect(body.x + 8f, y + 4f, 120f, 26f), $"Channel #{ch}:");
                string cur = net.GetChannelName(ch);
                string next = Widgets.TextField(new Rect(body.x + 130f, y, 260f, 26f), cur);
                if (next != cur) net.SetChannelName(ch, next);
                Widgets.Label(new Rect(body.x + 410f, y + 4f, 220f, 26f), $"Storages linked: {count}");
                y += 38f;
            }
        }
    }

    // =========================================================================
    // New Magical Furniture Comps (V8: Steam, Ink, Gravity/Dream, Runes, Astral, Magnetism)
    // =========================================================================

    public class CompProperties_SteamBath : CompProperties
    {
        public float radius = 4.5f;
        public CompProperties_SteamBath() => compClass = typeof(CompSteamBath);
    }

    public class CompSteamBath : ThingComp
    {
        private CompProperties_SteamBath Props => (CompProperties_SteamBath)props;
        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Map == null) return;
            foreach (Filth f in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius, true).OfType<Filth>().Take(4).ToList())
                f.Destroy();
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Min(1f, p.needs.rest.CurLevel + 0.04f);
                if (p.needs?.joy != null) p.needs.joy.CurLevel = Mathf.Min(1f, p.needs.joy.CurLevel + 0.04f);
                Hediff tox = p.health?.hediffSet?.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup);
                if (tox != null) tox.Severity = Mathf.Max(0f, tox.Severity - 0.03f);
            }
            FleckMaker.ThrowSmoke(parent.DrawPos, parent.Map, 1.1f);
        }
    }

    public class CompProperties_FloatingMeditationChair : CompProperties
    {
        public float radius = 3.5f;
        public float refineBoostHours = 0.06f;
        public CompProperties_FloatingMeditationChair() => compClass = typeof(CompFloatingMeditationChair);
    }

    public class CompFloatingMeditationChair : ThingComp
    {
        private static FieldInfo f_Refined;
        private static bool initRefined;
        private CompProperties_FloatingMeditationChair Props => (CompProperties_FloatingMeditationChair)props;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Map == null) return;
            if (!initRefined)
            {
                initRefined = true;
                f_Refined = AccessTools.Field(typeof(CompManaCore), "refined");
            }
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                CompManaCast mc = p.TryGetComp<CompManaCast>();
                if (mc != null && mc.MaxMana > 0f)
                    mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + 4.5f));
                CompManaCore core = p.TryGetComp<CompManaCore>();
                if (core != null && core.IsMage && core.Meditating && f_Refined != null)
                {
                    float cur = (float)f_Refined.GetValue(core);
                    f_Refined.SetValue(core, cur + Props.refineBoostHours);
                }
            }
        }
    }

    public class CompProperties_RuneWardCarpet : CompProperties
    {
        public float radius = 4.5f;
        public CompProperties_RuneWardCarpet() => compClass = typeof(CompRuneWardCarpet);
    }

    public class CompRuneWardCarpet : ThingComp
    {
        private CompProperties_RuneWardCarpet Props => (CompProperties_RuneWardCarpet)props;
        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Map == null) return;
            foreach (Filth f in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius, true).OfType<Filth>().Take(3).ToList())
                f.Destroy();
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                if (p.needs?.mood != null && p.needs.mood.CurLevel < 0.55f)
                    p.needs.mood.CurLevel = Mathf.Min(1f, p.needs.mood.CurLevel + 0.015f);
            }
        }
    }

    public class CompProperties_DreamerCouch : CompProperties
    {
        public float radius = 3.0f;
        public CompProperties_DreamerCouch() => compClass = typeof(CompDreamerCouch);
    }

    public class CompDreamerCouch : ThingComp
    {
        private CompProperties_DreamerCouch Props => (CompProperties_DreamerCouch)props;
        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Min(1f, p.needs.rest.CurLevel + 0.05f);
                if (p.needs?.joy != null) p.needs.joy.CurLevel = Mathf.Min(1f, p.needs.joy.CurLevel + 0.03f);
                Hediff nm = p.health?.hediffSet?.GetFirstHediffOfDef(ConcordanceDefOf.MOC_NightmareWaking);
                if (nm != null) p.health.RemoveHediff(nm);
            }
        }
    }

    public class CompProperties_CartographerAstrolabe : CompProperties
    {
        public float radius = 6.0f;
        public CompProperties_CartographerAstrolabe() => compClass = typeof(CompCartographerAstrolabe);
    }

    public class CompCartographerAstrolabe : ThingComp
    {
        private CompProperties_CartographerAstrolabe Props => (CompProperties_CartographerAstrolabe)props;
        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) <= Props.radius && !p.Downed)
                    p.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(28f, true);
            }
        }
    }

    public class CompProperties_QuietStarsLamp : CompProperties
    {
        public float radius = 6.5f;
        public CompProperties_QuietStarsLamp() => compClass = typeof(CompQuietStarsLamp);
    }

    public class CompQuietStarsLamp : ThingComp
    {
        private CompProperties_QuietStarsLamp Props => (CompProperties_QuietStarsLamp)props;
        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                if (p.needs?.rest != null && !p.Awake())
                    p.needs.rest.CurLevel = Mathf.Min(1f, p.needs.rest.CurLevel + 0.03f);
            }
        }
    }

    public class CompProperties_CuratorPodium : CompProperties
    {
        public float radius = 6.0f;
        public CompProperties_CuratorPodium() => compClass = typeof(CompCuratorPodium);
    }

    public class CompCuratorPodium : ThingComp
    {
        private CompProperties_CuratorPodium Props => (CompProperties_CuratorPodium)props;
        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius || p.Downed) continue;
                p.skills?.GetSkill(SkillDefOf.Social)?.Learn(16f, true);
                p.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(16f, true);
            }
        }
    }

    public class CompProperties_MagneticGearStand : CompProperties
    {
        public CompProperties_MagneticGearStand() => compClass = typeof(CompMagneticGearStand);
    }

    public class CompMagneticGearStand : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            Texture2D icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/ManaCrafting/MO_ManaCrystal", false) ?? BaseContent.BadTex;

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_SaveCivilian".Translate(),
                defaultDesc = "MOC_Gizmo_SaveCivilian_Desc".Translate(),
                icon = icon,
                action = () => SaveCurrent(false)
            };

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_SaveCombat".Translate(),
                defaultDesc = "MOC_Gizmo_SaveCombat_Desc".Translate(),
                icon = icon,
                action = () => SaveCurrent(true)
            };

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_SwapLoadout".Translate(),
                defaultDesc = "MOC_Gizmo_SwapLoadout_Desc".Translate(),
                icon = icon,
                action = SwapLoadout
            };
        }

        private Pawn TargetPawn()
        {
            Pawn p = Find.Selector.SingleSelectedThing as Pawn;
            if (p != null && p.IsColonist && p.Map == parent.Map) return p;
            return parent.Map?.mapPawns?.FreeColonistsSpawned?.OrderBy(c => c.Position.DistanceTo(parent.Position)).FirstOrDefault();
        }

        private void SaveCurrent(bool combat)
        {
            Pawn p = TargetPawn();
            GameComponent_ConcordanceStorageNet net = GameComponent_ConcordanceStorageNet.Self;
            if (p == null || net == null) return;
            SavedGearLoadout l = net.GetOrCreateLoadout(p);
            var ids = new List<int>();
            if (p.equipment?.Primary != null) ids.Add(p.equipment.Primary.thingIDNumber);
            if (p.apparel?.WornApparel != null) ids.AddRange(p.apparel.WornApparel.Select(a => a.thingIDNumber));
            if (combat) l.combatIds = ids;
            else l.civilianIds = ids;
            l.combatActive = combat;
            Messages.Message("MOC_Msg_LoadoutSaved".Translate(p.LabelShortCap, combat ? "Combat" : "Civilian"), p, MessageTypeDefOf.NeutralEvent, false);
        }

        private void SwapLoadout()
        {
            Pawn p = TargetPawn();
            GameComponent_ConcordanceStorageNet net = GameComponent_ConcordanceStorageNet.Self;
            if (p == null || net == null || parent.Map == null) return;
            SavedGearLoadout l = net.GetOrCreateLoadout(p);
            bool wantCombat = !l.combatActive;
            List<int> desired = wantCombat ? l.combatIds : l.civilianIds;
            if (desired == null || desired.Count == 0)
            {
                Messages.Message("MOC_Msg_LoadoutEmpty".Translate(), parent, MessageTypeDefOf.RejectInput, false);
                return;
            }

            // Drop current gear near the stand
            if (p.equipment?.Primary != null && !desired.Contains(p.equipment.Primary.thingIDNumber))
                p.equipment.TryDropEquipment(p.equipment.Primary, out _, parent.Position, false);
            foreach (Apparel worn in p.apparel?.WornApparel?.ToList() ?? new List<Apparel>())
            {
                if (!desired.Contains(worn.thingIDNumber))
                    p.apparel.TryDrop(worn, out _, parent.Position, false);
            }

            // Equip desired items from map floor or linked storage network
            foreach (int id in desired)
            {
                Thing found = parent.Map.listerThings.AllThings.FirstOrDefault(t => t.thingIDNumber == id && t.Spawned);
                if (found == null) continue;
                if (found.def.IsWeapon && found.TryGetComp<CompEquippable>() != null && p.equipment?.Primary == null)
                {
                    found.DeSpawn(DestroyMode.Vanish);
                    p.equipment.AddEquipment((ThingWithComps)found);
                }
                else if (found is Apparel ap && p.apparel != null && p.apparel.CanWearWithoutDroppingAnything(ap.def))
                {
                    ap.DeSpawn(DestroyMode.Vanish);
                    p.apparel.Wear(ap, false);
                }
            }
            l.combatActive = wantCombat;
            FleckMaker.ThrowLightningGlow(p.DrawPos, parent.Map, 0.9f);
            Messages.Message("MOC_Msg_LoadoutSwapped".Translate(p.LabelShortCap, wantCombat ? "Combat" : "Civilian"), p, MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
