using System;
using System.Collections.Generic;
using System.Linq;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    public class MainTabWindow_Concordance : MainTabWindow
    {
        private int activeTab = 0;
        private string searchFilter = "";
        private Vector2 scrollPos;

        public override Vector2 InitialSize => new Vector2(960f, 620f);

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, 440f, 32f), "MOC_Tab_Title".Translate());
            Text.Font = GameFont.Small;

            if (Widgets.ButtonText(new Rect(inRect.xMax - 404f, inRect.y + 2f, 194f, 26f), "MOC_V9_OpenButton".Translate()))
            {
                Find.WindowStack.Add(new Window_ConcordanceV9());
            }
            if (Widgets.ButtonText(new Rect(inRect.xMax - 204f, inRect.y + 2f, 200f, 26f), "MOC_Gizmo_OpenStorageNet".Translate()))
            {
                Find.WindowStack.Add(new Dialog_ConcordanceStorageNet());
            }

            bool sandboxOn = ConcordanceMod.Settings?.enableSandboxTab == true;
            var tabs = new List<string> { "Маги", "Отклон. (54)", "Комбо", "Совет", "V6: Ордена", "V7: Эпоха", "Журнал", "Справка" };
            if (sandboxOn) tabs.Add("Песочница");

            float tabW = (inRect.width - 12f) / tabs.Count;
            for (int i = 0; i < tabs.Count; i++)
            {
                Rect r = new Rect(inRect.x + i * tabW, inRect.y + 36f, tabW - 4f, 28f);
                GUI.color = activeTab == i ? new Color(0.95f, 0.85f, 0.45f) : Color.white;
                if (Widgets.ButtonText(r, tabs[i])) { activeTab = i; scrollPos = Vector2.zero; }
                GUI.color = Color.white;
            }

            Rect body = new Rect(inRect.x, inRect.y + 72f, inRect.width, inRect.height - 76f);
            Widgets.DrawLineHorizontal(body.x, body.y - 4f, body.width);

            switch (activeTab)
            {
                case 0: DrawMagesTab(body); break;
                case 1: DrawDivergentsTab(body); break;
                case 2: DrawCombosTab(body); break;
                case 3: DrawCouncilTab(body); break;
                case 4: DrawV6Tab(body); break;
                case 5: DrawV7Tab(body); break;
                case 6: DrawJournalTab(body); break;
                case 7: DrawEncyclopediaTab(body); break;
                case 8: if (sandboxOn) DrawSandboxTab(body); break;
            }
        }

        private void DrawMagesTab(Rect body)
        {
            var v4 = GameComponent_ConcordanceV4.Self;
            var gc = GameComponent_Concordance.Self;
            float stars = GameComponent_Notoriety.Self?.Stars ?? 0f;
            int nodes = 0, mirrors = 0;
            if (Find.CurrentMap != null)
            {
                ThingDef cn = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode");
                ThingDef mf = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_MirrorFacet");
                if (cn != null) nodes = Find.CurrentMap.listerThings.ThingsOfDef(cn).Count;
                if (mf != null) mirrors = Find.CurrentMap.listerThings.ThingsOfDef(mf).Count;
            }
            Widgets.Label(new Rect(body.x, body.y, 620f, 24f), "MOC_Tab_Summary".Translate(nodes, mirrors, stars.ToString("F1")));
            searchFilter = Widgets.TextField(new Rect(body.xMax - 240f, body.y, 240f, 24f), searchFilter);

            Rect outer = new Rect(body.x, body.y + 32f, body.width, body.height - 32f);
            var mages = PawnsFinder.AllMaps_FreeColonistsSpawned
                .Where(p => p.TryGetComp<CompManaCore>()?.IsMage == true)
                .Where(p => string.IsNullOrEmpty(searchFilter) || p.LabelShortCap.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();

            Rect view = new Rect(0f, 0f, outer.width - 20f, Mathf.Max(outer.height, mages.Count * 36f + 20f));
            Widgets.BeginScrollView(outer, ref scrollPos, view);
            float y = 4f;
            foreach (Pawn p in mages)
            {
                Rect row = new Rect(0f, y, view.width, 32f);
                if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);

                bool licensed = AwakeningAndControlUtil.IsRegisteredWithConcordance(p);
                bool unreg = p.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_UnregisteredCore) == true;
                MageAlignment align = v4?.GetAlignment(p) ?? MageAlignment.Neutral;
                MagePreset preset = v4?.GetPreset(p) ?? MagePreset.Balanced;
                CompManaCast mc = p.TryGetComp<CompManaCast>();

                Widgets.Label(new Rect(6f, y + 5f, 150f, 22f), p.LabelShortCap);
                GUI.color = licensed ? new Color(0.55f, 0.92f, 0.78f) : (unreg ? new Color(0.95f, 0.45f, 0.45f) : Color.gray);
                Widgets.Label(new Rect(160f, y + 5f, 180f, 22f), licensed ? "Лицензия" : (unreg ? "Нелегал" : "Пробуждён"));
                GUI.color = Color.white;

                Widgets.Label(new Rect(345f, y + 5f, 110f, 22f), align == MageAlignment.Peacemaker ? "Миротворец" : (align == MageAlignment.Merciless ? "Жестокий" : "Нейтрален"));
                if (mc != null) Widgets.Label(new Rect(460f, y + 5f, 90f, 22f), $"{mc.Mana:F0}/{mc.MaxMana:F0}");

                string pLbl = preset == MagePreset.Combat ? "Бой" : (preset == MagePreset.Peaceful ? "Мирный" : "Охрана");
                if (Widgets.ButtonText(new Rect(560f, y + 3f, 95f, 26f), pLbl))
                {
                    v4?.SetPreset(p, (MagePreset)(((int)preset + 1) % 3));
                }
                if (!licensed && Widgets.ButtonText(new Rect(662f, y + 3f, 100f, 26f), "Лицензия"))
                {
                    AwakeningAndControlUtil.LegalizeCore(p, 0.4f);
                }
                MageRole mrole = ConcordanceAddonHooksV5.GetRole(p);
                string rLbl = mrole == MageRole.Interceptor ? "Перехв." : (mrole == MageRole.Healer ? "Лекарь" : (mrole == MageRole.Warden ? "Конвоир" : (mrole == MageRole.Battery ? "Мана-донор" : "Унив.")));
                if (Widgets.ButtonText(new Rect(768f, y + 3f, 88f, 26f), rLbl))
                {
                    ConcordanceAddonHooksV5.SetRole(p, (MageRole)(((int)mrole + 1) % 5));
                }
                if (Widgets.ButtonText(new Rect(860f, y + 3f, 70f, 26f), "MOC_Tab_Jump".Translate()))
                {
                    CameraJumper.TryJumpAndSelect(p);
                }
                y += 35f;
            }
            Widgets.EndScrollView();
        }

        private void DrawDivergentsTab(Rect body)
        {
            var vars = DefDatabase<AffinityVariantDef>.AllDefsListForReading
                .Where(v => ConcordanceAffinities.All.Any(a => a.Key == v.parent))
                .OrderBy(v => v.parent).ThenBy(v => v.defName).ToList();
            var disc = GameComponent_ConcordanceV4.Self?.discoveredDivergents ?? new HashSet<string>();

            Widgets.Label(new Rect(body.x, body.y, body.width, 24f), $"Открыто отклонённых веток: {disc.Count(d => vars.Any(v => v.defName == d))} / {vars.Count} (работают прямо в родном окне стихий 4★–6★!)");
            Rect outer = new Rect(body.x, body.y + 30f, body.width, body.height - 30f);
            Rect view = new Rect(0f, 0f, outer.width - 20f, vars.Count * 28f + 16f);
            Widgets.BeginScrollView(outer, ref scrollPos, view);
            float y = 0f;
            foreach (AffinityVariantDef v in vars)
            {
                bool found = disc.Contains(v.defName);
                ColorUtility.TryParseHtmlString(v.color, out Color col);
                GUI.color = found ? col : new Color(0.65f, 0.65f, 0.65f);
                Widgets.Label(new Rect(8f, y + 3f, 230f, 22f), $"{v.LabelCap} ({v.defName})");
                GUI.color = Color.white;
                Widgets.Label(new Rect(245f, y + 3f, 140f, 22f), $"<- {v.parent}");
                Widgets.Label(new Rect(390f, y + 3f, 480f, 22f), v.description);
                y += 28f;
            }
            Widgets.EndScrollView();
        }

        private void DrawCombosTab(Rect body)
        {
            var disc = GameComponent_ConcordanceV4.Self?.discoveredCombos ?? new HashSet<string>();
            Widgets.Label(new Rect(body.x, body.y, body.width, 24f), $"Открыто комбо между школами: {disc.Count} / {ComboReactionSystem.All.Length}");
            float y = body.y + 34f;
            foreach (ComboSpec c in ComboReactionSystem.All)
            {
                bool ok = disc.Contains(c.Id);
                GUI.color = ok ? new Color(0.95f, 0.85f, 0.45f) : Color.gray;
                Widgets.Label(new Rect(body.x + 8f, y, 250f, 24f), $"{(ok ? "[+] " : "[ ] ")}{c.RuName} ({c.SchoolA} + {c.SchoolB})");
                GUI.color = Color.white;
                Widgets.Label(new Rect(body.x + 280f, y, body.width - 290f, 24f), c.RuDesc);
                y += 30f;
            }
        }

        private void DrawCouncilTab(Rect body)
        {
            var v4 = GameComponent_ConcordanceV4.Self;
            var gc = GameComponent_Concordance.Self;
            if (v4 == null) return;
            float y = body.y + 4f;
            float stars = GameComponent_Notoriety.Self?.Stars ?? 0f;
            Widgets.Label(new Rect(body.x, y, body.width, 24f), $"Розыск Совета: {stars:F1} зв.  |  Ранг Гильдии: {v4.guildRank}/5  |  Рейтинг Дома: {v4.houseReputation:+0;-0;0}  |  Долг Банку: {v4.bankDebtSilver:F0} сер.");
            y += 28f;

            // Buttons row
            if (Widgets.ButtonText(new Rect(body.x, y, 200f, 30f), "Повысить ранг (500 сер.)"))
            {
                if (Find.CurrentMap != null && TradeUtility.ColonyHasEnoughSilver(Find.CurrentMap, 500) && v4.guildRank < 5)
                {
                    TradeUtility.LaunchSilver(Find.CurrentMap, 500);
                    v4.guildRank++;
                    v4.AddLog($"Повышен ранг в Гильдии до {v4.guildRank}.");
                }
            }
            if (Widgets.ButtonText(new Rect(body.x + 210f, y, 200f, 30f), "Подкупить инспектора (400)"))
            {
                if (Find.CurrentMap != null && TradeUtility.ColonyHasEnoughSilver(Find.CurrentMap, 400))
                {
                    TradeUtility.LaunchSilver(Find.CurrentMap, 400);
                    AwakeningAndControlUtil.ReduceCouncilHeat(1.0f, "Bribe");
                    v4.AddLog("Инспектор Совета подкуплен (-1.0 зв.).");
                }
            }
            if (Widgets.ButtonText(new Rect(body.x + 420f, y, 210f, 30f), "Займ в Банке (+600 сер.)"))
            {
                if (Find.CurrentMap != null && v4.bankDebtSilver < 1200f)
                {
                    v4.bankDebtSilver += 600f;
                    Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver); sil.stackCount = 600;
                    DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(Find.CurrentMap), Find.CurrentMap, new[] { sil }, 90, false, false, false);
                    v4.AddLog("Взят займ в Магическом банке: 600 серебра.");
                }
            }
            if (Widgets.ButtonText(new Rect(body.x + 640f, y, 260f, 30f), v4.freeCityDeclared ? "Вольный город: ВКЛ" : "Объявить Вольный город"))
            {
                v4.freeCityDeclared = !v4.freeCityDeclared;
                v4.AddLog(v4.freeCityDeclared ? "Колония объявлена Вольным городом!" : "Статус Вольного города снят.");
            }
            y += 42f;

            // Prisoners quick-negotiation button
            var prisoners = Find.CurrentMap?.mapPawns.PrisonersOfColonySpawned.ToList() ?? new List<Pawn>();
            if (prisoners.Count > 0)
            {
                Widgets.Label(new Rect(body.x, y, 300f, 24f), $"Пленные для переговоров / суда ({prisoners.Count}):");
                y += 24f;
                foreach (Pawn pr in prisoners.Take(4))
                {
                    if (Widgets.ButtonText(new Rect(body.x, y, 280f, 26f), $"Переговоры: {pr.LabelShortCap}"))
                        Find.WindowStack.Add(new Dialog_PrisonerNegotiation(pr));
                    y += 30f;
                }
            }

            y += 12f;
            Widgets.Label(new Rect(body.x, y, 400f, 24f), "Репутация слова у фракций:");
            y += 24f;
            if (gc != null && Find.FactionManager != null)
            {
                foreach (Faction f in Find.FactionManager.AllFactionsVisible.Where(x => !x.IsPlayer && !x.def.hidden))
                {
                    float rep = gc.GetWordRep(f);
                    Widgets.Label(new Rect(body.x + 8f, y, 280f, 22f), f.Name);
                    Widgets.Label(new Rect(body.x + 300f, y, 160f, 22f), $"{rep:+0;-0;0}");
                    y += 22f;
                    if (y > body.yMax - 20f) break;
                }
            }
        }

        private void DrawV6Tab(Rect body)
        {
            var v6 = GameComponent_ConcordanceV6.Self;
            if (v6 == null) return;
            Rect view = new Rect(0f, 0f, body.width - 20f, 700f);
            Widgets.BeginScrollView(body, ref scrollPos, view);
            float y = 4f;

            // #1 Four Great Orders
            GUI.color = new Color(0.95f, 0.85f, 0.45f);
            Widgets.Label(new Rect(4f, y, 500f, 24f), "4 Великих Ордена (глобальная экономика маны):");
            GUI.color = Color.white;
            y += 24f;
            Widgets.Label(new Rect(8f, y, view.width, 22f), $"Академия: {v6.orderAcademy:F0}%   |   Инквизиция: {v6.orderInquisition:F0}%   |   Синдикат: {v6.orderSyndicate:F0}%   |   Антимагия: {v6.orderAntiMagic:F0}%");
            y += 26f;

            // #8 7 Monoliths & #4 Academy graduates
            Widgets.Label(new Rect(8f, y, view.width, 22f), $"Древние монолиты: {v6.monolithsFound}/7   |   Выпускников Академии: {v6.graduatesCount}   |   Клановых техник: {v6.clanTechniques.Count}");
            y += 28f;

            // #3 Create a Clan Hybrid Technique
            if (Widgets.ButtonText(new Rect(8f, y, 280f, 28f), "Записать технику клана (Spellforge)"))
            {
                string[] pool = ConcordanceAffinities.All.Select(a => a.Key).ToArray();
                string a = pool[Rand.Range(0, pool.Length)], b = pool[Rand.Range(0, pool.Length)];
                v6.clanTechniques.Add(new ClanTechnique { name = $"{a}-{b} №{v6.clanTechniques.Count + 1}", schoolA = a, schoolB = b, mastery = 1 });
                GameComponent_ConcordanceV4.Self?.AddLog($"Создана новая техника клана: {a} + {b}!");
            }
            if (Widgets.ButtonText(new Rect(298f, y, 260f, 28f), "Обновить доску дел Пристава"))
                v6.RefreshMarshalBoard();
            y += 38f;

            // #10 IF -> THEN AI Automation Rules
            GUI.color = new Color(0.95f, 0.85f, 0.45f);
            Widgets.Label(new Rect(4f, y, 500f, 24f), "Автоматизм ИИ магов (правила ЕСЛИ -> ТО):");
            GUI.color = Color.white;
            y += 24f;
            foreach (var r in v6.aiRules)
            {
                bool en = r.enabled;
                Widgets.CheckboxLabeled(new Rect(8f, y, 420f, 24f), $"ЕСЛИ {r.conditionLabel}  ->  ТО {r.actionLabel}", ref en);
                r.enabled = en;
                y += 24f;
            }
            y += 12f;

            // #11 Weekly Marshal Board Contracts
            GUI.color = new Color(0.95f, 0.85f, 0.45f);
            Widgets.Label(new Rect(4f, y, 500f, 24f), "Доска дел Пристава Совета:");
            GUI.color = Color.white;
            y += 26f;
            foreach (var c in v6.marshalContracts)
            {
                Widgets.Label(new Rect(8f, y + 3f, 340f, 22f), $"{(c.completed ? "[Вып.] " : "")}{c.title} ({c.rewardSilver} сер.)");
                if (!c.completed)
                {
                    if (Widgets.ButtonText(new Rect(360f, y, 130f, 24f), "Честно (+Совет)"))
                        v6.CompleteMarshalContract(c, false);
                    if (Widgets.ButtonText(new Rect(500f, y, 150f, 24f), "Тайно (+Синдикат)"))
                        v6.CompleteMarshalContract(c, true);
                }
                y += 28f;
            }

            // #2 Prison Labor redemption progress
            var pris = Find.CurrentMap?.mapPawns.PrisonersOfColonySpawned.ToList() ?? new List<Pawn>();
            if (pris.Count > 0)
            {
                y += 12f;
                GUI.color = new Color(0.95f, 0.85f, 0.45f);
                Widgets.Label(new Rect(4f, y, 500f, 24f), "Искупление пленных (Prison Labor):");
                GUI.color = Color.white;
                y += 24f;
                foreach (Pawn pr in pris.Take(6))
                {
                    Widgets.Label(new Rect(8f, y, 360f, 22f), $"{pr.LabelShortCap}: {v6.GetRedemption(pr):F0}%");
                    y += 22f;
                }
            }

            Widgets.EndScrollView();
        }

        private void DrawV7Tab(Rect body)
        {
            var v7 = GameComponent_ConcordanceV7.Self;
            if (v7 == null) return;
            Rect view = new Rect(0f, 0f, body.width - 20f, 760f);
            Widgets.BeginScrollView(body, ref scrollPos, view);
            float y = 4f;

            // House Emblem & Color
            GUI.color = v7.HouseColor;
            Widgets.Label(new Rect(4f, y, 420f, 26f), $"{v7.houseName}  —  «{v7.houseMotto}»");
            GUI.color = Color.white;
            if (Widgets.ButtonText(new Rect(440f, y, 160f, 26f), "Сменить цвет Дома"))
                v7.houseColorIndex = (v7.houseColorIndex + 1) % 5;
            if (Widgets.ButtonText(new Rect(610f, y, 150f, 26f), v7.quietAlarmActive ? "Тревога: ВКЛ" : "Тихая тревога"))
                v7.ToggleQuietAlarm(Find.CurrentMap);
            if (Widgets.ButtonText(new Rect(770f, y, 140f, 26f), "Чинить руны"))
                v7.RepairAllDefenses(Find.CurrentMap);
            y += 34f;

            // Epoch, Gazette, Rumors & Tradition
            string[] epNames = { "Изобилие (−розыск, +мана)", "Подозрение (+розыск)", "Разломы (+крист., +мана)", "Возрождение (+опыт учёбы)" };
            Widgets.Label(new Rect(8f, y, view.width, 22f), $"Эпоха мира: {epNames[(int)v7.currentEpoch]}   |   Слухи: {v7.globalRumors:+0;-0;0}   |   Традиция Дома: {v7.dominantTradition}   |   Ядро: {v7.crystalCoreLevel}/5   |   Слои руин: {v7.vaultDepth}   |   Архив: {v7.archiveSnapshots.Count}");
            y += 24f;
            Widgets.Label(new Rect(8f, y, view.width, 22f), $"Газета мира: {v7.lastGazette}");
            y += 30f;

            // Action Buttons row
            if (Widgets.ButtonText(new Rect(8f, y, 180f, 28f), "Выборы главы магов")) v7.HoldAnnualElection(Find.CurrentMap);
            if (Widgets.ButtonText(new Rect(198f, y, 180f, 28f), "День амнистии")) v7.DeclareAmnestyDay(Find.CurrentMap);
            if (Widgets.ButtonText(new Rect(388f, y, 220f, 28f), v7.archmageBluffActive ? "Блеф Архимага: ВКЛ" : "Пустить слух об Архимаге"))
                v7.archmageBluffActive = !v7.archmageBluffActive;
            if (Widgets.ButtonText(new Rect(618f, y, 220f, 28f), "Авто-наставник: ВЫБРАТЬ"))
            {
                Pawn sel = Find.Selector.SingleSelectedThing as Pawn;
                if (sel != null) { v7.designatedMentorId = sel.thingIDNumber; GameComponent_ConcordanceV4.Self?.AddLog($"Авто-наставником назначен {sel.LabelShortCap}."); }
            }
            y += 38f;

            // Active world events (Sky City, Rebel Uprising, Truce Offer, Siege Staging Camp)
            if (v7.SkyCityOverhead)
            {
                GUI.color = new Color(0.55f, 0.85f, 1.0f);
                Widgets.Label(new Rect(8f, y, 420f, 24f), "Над базой парит Небесный Город Академии!");
                GUI.color = Color.white;
                if (Widgets.ButtonText(new Rect(440f, y, 240f, 26f), "Обменять 3 крист. -> свитки+240с"))
                    v7.TradeWithSkyCity(Find.CurrentMap);
                y += 32f;
            }
            if (v7.rebelUprisingActive)
            {
                GUI.color = new Color(0.95f, 0.45f, 0.45f);
                Widgets.Label(new Rect(8f, y, 420f, 24f), "АКТИВНО ВОССТАНИЕ НЕЛЕГАЛОВ! Выберите сторону:");
                GUI.color = Color.white;
                if (Widgets.ButtonText(new Rect(440f, y, 160f, 26f), "Помочь Совету")) v7.ResolveRebelUprising(true, Find.CurrentMap);
                if (Widgets.ButtonText(new Rect(610f, y, 160f, 26f), "Поддержать мятеж")) v7.ResolveRebelUprising(false, Find.CurrentMap);
                y += 32f;
            }
            if (v7.truceOfferActive)
            {
                GUI.color = new Color(0.95f, 0.85f, 0.45f);
                Widgets.Label(new Rect(8f, y, 420f, 24f), "Враг просит о перемирии посреди боя (выкуп)!");
                GUI.color = Color.white;
                if (Widgets.ButtonText(new Rect(440f, y, 200f, 26f), "Принять перемирие")) v7.AcceptTruceOffer(Find.CurrentMap);
                y += 32f;
            }
            if (v7.siegeCampActive)
            {
                GUI.color = new Color(0.95f, 0.65f, 0.35f);
                Widgets.Label(new Rect(8f, y, 420f, 24f), "На краю карты готовится осадный лагерь!");
                GUI.color = Color.white;
                if (Widgets.ButtonText(new Rect(440f, y, 180f, 26f), "Выкрасть припасы")) v7.StealSiegeSupplies(Find.CurrentMap);
                if (Widgets.ButtonText(new Rect(630f, y, 180f, 26f), "Договориться")) v7.NegotiateSiege(Find.CurrentMap);
                y += 32f;
            }

            // Colony Charter Laws (4 laws!)
            GUI.color = new Color(0.95f, 0.85f, 0.45f);
            Widgets.Label(new Rect(4f, y, 500f, 24f), "Устав колонии (4 закона):");
            GUI.color = Color.white;
            y += 24f;
            Widgets.CheckboxLabeled(new Rect(8f, y, 420f, 24f), "Никого не добивать / без казней", ref v7.lawNoExecutions);
            Widgets.CheckboxLabeled(new Rect(440f, y, 420f, 24f), "Оружие только с разрешения", ref v7.lawWeaponPermits);
            y += 24f;
            Widgets.CheckboxLabeled(new Rect(8f, y, 420f, 24f), "Контрабанда разрешена ночью", ref v7.lawNightContraband);
            Widgets.CheckboxLabeled(new Rect(440f, y, 420f, 24f), "Все равны перед законом", ref v7.lawEqualUnderLaw);
            y += 36f;

            // Favorite Spells & Titles per Mage (#37, #40)
            GUI.color = new Color(0.95f, 0.85f, 0.45f);
            Widgets.Label(new Rect(4f, y, 600f, 24f), "Титулы и любимые заклинания магов:");
            GUI.color = Color.white;
            y += 24f;
            foreach (Pawn m in PawnsFinder.AllMaps_FreeColonistsSpawned.Where(x => x.TryGetComp<CompManaCore>()?.IsMage == true))
            {
                string ttl = v7.GetTitle(m);
                string fav = v7.GetFavoriteSpell(m);
                Widgets.Label(new Rect(8f, y, view.width - 16f, 22f), $"{m.LabelShortCap}{(string.IsNullOrEmpty(ttl) ? "" : $"  «{ttl}»")}   —   любимое: {fav}");
                y += 22f;
            }

            Widgets.EndScrollView();
        }

        private void DrawJournalTab(Rect body)
        {
            var j = GameComponent_ConcordanceV4.Self?.journal ?? new List<string>();
            Rect view = new Rect(0f, 0f, body.width - 20f, Mathf.Max(body.height, j.Count * 24f + 20f));
            Widgets.BeginScrollView(body, ref scrollPos, view);
            float y = 4f;
            foreach (string line in j)
            {
                Widgets.Label(new Rect(8f, y, view.width - 12f, 22f), line);
                y += 24f;
            }
            if (j.Count == 0) Widgets.Label(new Rect(8f, 8f, 500f, 24f), "Пока записей нет.");
            Widgets.EndScrollView();
        }

        private void DrawEncyclopediaTab(Rect body)
        {
            Rect view = new Rect(0f, 0f, body.width - 20f, ConcordanceAffinities.All.Length * 48f + 20f);
            Widgets.BeginScrollView(body, ref scrollPos, view);
            float y = 4f;
            foreach (var spec in ConcordanceAffinities.All)
            {
                GUI.color = spec.Color;
                Widgets.Label(new Rect(8f, y, 200f, 22f), $"{("MO_Affinity_" + spec.Key).Translate()} ({spec.Key})");
                GUI.color = Color.white;
                Widgets.Label(new Rect(215f, y, view.width - 225f, 40f), ("MO_Grimoire_Line_" + spec.Key).Translate());
                y += 46f;
            }
            Widgets.EndScrollView();
        }

        private void DrawSandboxTab(Rect body)
        {
            float y = body.y + 8f;
            Widgets.Label(new Rect(body.x, y, body.width, 28f), "РЕЖИМ ПЕСОЧНИЦЫ (включён в настройках мода — для тестирования):");
            y += 34f;
            if (Widgets.ButtonText(new Rect(body.x, y, 280f, 34f), "Сбросить розыск Совета в 0"))
                AwakeningAndControlUtil.ReduceCouncilHeat(99f, "Sandbox");
            if (Widgets.ButtonText(new Rect(body.x + 295f, y, 280f, 34f), "+10 очков чар выбранному магу"))
            {
                Pawn sel = Find.Selector.SingleSelectedThing as Pawn;
                if (sel != null) AwakeningAndControlUtil.GrantBonusSpellPoints(sel, 10);
            }
            y += 44f;
            if (Widgets.ButtonText(new Rect(body.x, y, 280f, 34f), "Открыть все комбо и ветки в журнале"))
            {
                var v4 = GameComponent_ConcordanceV4.Self;
                foreach (var c in ComboReactionSystem.All) v4?.discoveredCombos.Add(c.Id);
                foreach (var v in DefDatabase<AffinityVariantDef>.AllDefsListForReading.Where(x => ConcordanceAffinities.All.Any(a => a.Key == x.parent))) v4?.discoveredDivergents.Add(v.defName);
            }
            if (Widgets.ButtonText(new Rect(body.x + 295f, y, 280f, 34f), "Очистить загрязнение земли на карте"))
            {
                if (Find.CurrentMap != null) GameComponent_ConcordanceV4.Self?.CleanseCorruption(Find.CurrentMap, Find.CurrentMap.Center, 999f);
            }
        }
    }
}
