#!/usr/bin/env python3
"""Adds V2 + cross-DLC (incl. Odyssey) assets, MagicTree links, RU+EN Keyed & DefInjected entries."""
import sys
import xml.etree.ElementTree as ET
import xml.sax.saxutils as sx
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "scripts"))
import generate_content as gc  # noqa: E402

SCHOOL_COLORS = {s["key"]: s["color"] for s in gc.SCHOOLS}
TIER_IDX = {t: i for i, t in enumerate(gc.TIERS)}


def esc(s: str) -> str:
    return sx.escape(str(s), {'"': "&quot;"})


def append_keyed(path: Path, entries):
    txt = path.read_text(encoding="utf-8")
    existing = set()
    root = ET.fromstring(txt)
    for ch in root:
        existing.add(ch.tag)
    add_lines = [f"  <{k}>{esc(v)}</{k}>" for k, v in entries if k not in existing]
    if not add_lines:
        return
    txt = txt.replace("</LanguageData>", "\n".join(add_lines) + "\n</LanguageData>")
    path.write_text(txt, encoding="utf-8")


def append_def_injected(path: Path, entries):
    path.parent.mkdir(parents=True, exist_ok=True)
    if not path.exists():
        path.write_text('<?xml version="1.0" encoding="utf-8"?>\n<LanguageData>\n</LanguageData>\n', encoding="utf-8")
    txt = path.read_text(encoding="utf-8")
    root = ET.fromstring(txt)
    existing = {ch.tag for ch in root}
    add_lines = [f"  <{k}>{esc(v)}</{k}>" for k, v in entries if k not in existing]
    if not add_lines:
        return
    txt = txt.replace("</LanguageData>", "\n".join(add_lines) + "\n</LanguageData>")
    path.write_text(txt, encoding="utf-8")


def attach_v2_spells_to_trees():
    """Place V2 spells cleanly on outer X columns (-560, +560) with strictly climbing Y from core."""
    v2_tree = ET.parse(ROOT / "Defs" / "Spells" / "Spells_V2_Deep.xml").getroot()
    by_aff = {}
    for sp in v2_tree:
        dn = sp.find("defName").text.strip()
        aff = sp.find("affinity").text.strip()
        tier = sp.find("tier").text.strip()
        by_aff.setdefault(aff, []).append((dn, tier))

    tier_y = {"Novice": -290, "Adept": -900, "Expert": -1480, "Saint": -2050, "King": -2600}
    for aff, items in by_aff.items():
        tpath = ROOT / "Defs" / "MagicTrees" / f"MagicTree_{aff}.xml"
        txt = tpath.read_text(encoding="utf-8")
        # Group by side lane so nodes never overlap existing -320/0/+320 lanes
        left_prev = "core"
        right_prev = "core"
        add_nodes = []
        add_links = []
        for idx, (dn, tier) in enumerate(sorted(items, key=lambda x: TIER_IDX.get(x[1], 0))):
            if dn in txt:
                continue
            nid = "v2_" + dn.split("_")[-1].lower()
            side_left = (idx % 2 == 0)
            x = -560 if side_left else 560
            y = tier_y.get(tier, -900) - (idx // 2) * 160
            # Never land directly on horizontal tier boundary
            if y in (-560, -1120, -1680, -2240, -2800, -3360):
                y -= 40
            add_nodes.append(f'      <li><id>{nid}</id><spell>{dn}</spell><pos>{x},{y}</pos></li>')
            prev = left_prev if side_left else right_prev
            add_links.append(f'      <li>{prev} {nid}</li>')
            if side_left:
                left_prev = nid
            else:
                right_prev = nid
        if add_nodes:
            txt = txt.replace("    </nodes>", "\n".join(add_nodes) + "\n    </nodes>")
            txt = txt.replace("    </links>", "\n".join(add_links) + "\n    </links>")
            tpath.write_text(txt, encoding="utf-8")


def generate_v2_pngs():
    # Spell icons for Domains & V2 deep spells
    idx = 0
    for xml_name in ("Spells_Domains.xml", "Spells_V2_Deep.xml"):
        root = ET.parse(ROOT / "Defs" / "Spells" / xml_name).getroot()
        for sp in root:
            dn = sp.find("defName").text.strip()
            aff = sp.find("affinity").text.strip()
            tier = sp.find("tier").text.strip()
            col = SCHOOL_COLORS.get(aff, "#A8C0FF")
            gc.generate_spell_icon(dn, aff, col, TIER_IDX.get(tier, 6), idx)
            idx += 1

    # V2 & DLC items / artefacts / weapons
    items = [
        ("Things/Item/MOC_GuildApprenticePack.png", "#5EC2B7", "scroll"),
        ("Things/Item/MOC_UnstableBloodFocus.png", "#C82848", "orb"),
        ("Things/Item/MOC_RecoilTonic.png", "#7AD680", "potion"),
        ("Things/Item/MOC_DreamCrystal.png", "#B38AFF", "relic"),
        ("Things/Item/MOC_EmptyAmpoule.png", "#C8E2E8", "potion"),
        ("Things/Item/MOC_Artefact_WatchWand.png", "#5EC2B7", "circlet"),
        ("Things/Item/MOC_Artefact_DreamerLocket.png", "#9B72FF", "orb"),
        ("Things/Item/MOC_Artefact_TruceBell.png", "#F5D98E", "orb"),
        # DLC items
        ("Things/Item/Weapons/MOC_Staff_PsyConcord.png", "#E8D58E", "staff"),
        ("Things/Item/MOC_CharterOfEnlightenment.png", "#F5E2A0", "scroll"),
        ("Things/Item/MOC_GeneSeal.png", "#72E8B2", "relic"),
        ("Things/Item/MOC_MechManaCell.png", "#4DB8FF", "orb"),
        ("Things/Item/MOC_VoidTrueLens.png", "#B652E0", "glasses"),
        ("Things/Item/MOC_BioferriteManaCell.png", "#9C2C78", "orb"),
        ("Things/Item/MOC_VacAlloyPlate.png", "#A8C2E8", "relic"),
        ("Things/Item/MOC_OdysseyCompass.png", "#F2C45A", "orb"),
        ("Things/Item/MOC_OdysseyFlask.png", "#76C8FF", "potion"),
        ("Things/Item/Weapons/MOC_StarlightStaff.png", "#88B4FF", "staff"),
    ]
    for path, col, shape in items:
        gc.generate_item_icon(path, col, shape)

    # V2 & DLC buildings
    buildings = [
        ("MOC_ContourNode", "#F2B84B", "rune"),
        ("MOC_TarPatch", "#524432", "rune"),
        ("MOC_MirrorFacet", "#E392D8", "obelisk"),
        ("MOC_RuneWallPanel", "#F2B84B", "bench"),
        ("MOC_NegotiationTable", "#5EC2B7", "bench"),
        ("MOC_BindingPost", "#5EC2B7", "obelisk"),
        ("MOC_OathLectern", "#F5F0C4", "altar"),
        ("MOC_DreamcatcherHeadboard", "#9B72FF", "rune"),
        ("MOC_DreamCanopy", "#9B72FF", "bed"),
        ("MOC_LightGuide", "#FFF0B0", "lamp"),
        ("MOC_MemoryMirror", "#B89BFF", "obelisk"),
        ("MOC_StillBench", "#74D14C", "bench"),
        # DLC buildings
        ("MOC_PsyConcordAltar", "#E8D58E", "altar"),
        ("MOC_SermonLectern", "#F5D98E", "altar"),
        ("MOC_MechManaCharger", "#4DB8FF", "battery"),
        ("MOC_GeneSplicer", "#72E8B2", "bed"),
        ("MOC_VoidContainmentPylon", "#B652E0", "obelisk"),
        ("MOC_GravAnchorPylon", "#7B68EE", "obelisk"),
        ("MOC_VoidAetherCondenser", "#76C8FF", "battery"),
        ("MOC_RiftBeacon", "#D93870", "lamp"),
        ("MOC_StarlightLamp", "#B4D4FF", "lamp"),
    ]
    for name, col, kind in buildings:
        gc.generate_building_icon(name, col, kind)


def update_localization():
    en_keys = [
        ("MOC_Msg_Surrendered", "{PAWN} laid down arms and surrendered alive! (Resolve: {RES}%)"),
        ("MOC_Msg_ResolveRead", "{PAWN} Resolve: {RES}% | Armed: {WPN} | Faction Word Rep: {REP}"),
        ("MOC_Msg_JointSolo", "{PAWN} tethered solo — bring a second colonist within 6 cells for Joint Capture."),
        ("MOC_Msg_SafeExit", "{PAWN} accepted safe exit! Word Reputation with {FACTION} increased."),
        ("MOC_Msg_GuildAwakened", "{PAWN} completed Guild apprenticeship and is now registered (0 Council stars)."),
        ("MOC_Msg_BloodFocusUsed", "{PAWN} survived the forbidden Blood Focus rite ({AFF})! 3 days of heavy recoil."),
        ("MOC_Msg_RecoilEased", "{PAWN}'s Awakening Recoil shortened by 1 day."),
        ("MOC_Msg_PanelTriggered", "Wall panel pulsed {0} authorised contour node(s)."),
        ("MOC_Msg_NoPrisoner", "No prisoner found on this map to parole."),
        ("MOC_Msg_PrisonerParoled", "{PAWN} was paroled alive! Word Reputation with {FACTION} rose."),
        ("MOC_Err_NoRecoil", "Pawn is not suffering from Awakening Recoil."),
        ("MOC_Council_BloodFocus", "{PAWN} performed a forbidden blood-focus rite"),
        ("MOC_Gizmo_CycleFilter", "Filter: {0}"),
        ("MOC_Gizmo_CycleFilter_Desc", "Switch which pawns trigger this Rune Contour Node."),
        ("MOC_Gizmo_PulseNode", "Manual pulse"),
        ("MOC_Gizmo_PulseNode_Desc", "Trigger this Rune Contour Node immediately."),
        ("MOC_Gizmo_WallPanelFire", "Trigger authorised runes"),
        ("MOC_Gizmo_WallPanelFire_Desc", "Non-mages can activate every contour node inside radius."),
        ("MOC_Gizmo_RotateMirror", "Rotate: {0}°"),
        ("MOC_Gizmo_MirrorMode", "Mode: {0}"),
        ("MOC_Gizmo_ParoleCaptive", "Parole captive (+Rep)"),
        ("MOC_Gizmo_ParoleCaptive_Desc", "Release the nearest prisoner safely to improve faction Word Reputation."),
        ("MOC_Gizmo_ConvertBioferrite", "Bioferrite -> Crystal"),
        ("MOC_Gizmo_ConvertBioferrite_Desc", "Converts 5 Bioferrite into 1 pure Mana Crystal."),
    ]
    ru_keys = [
        ("MOC_Msg_Surrendered", "{PAWN} сложил(а) оружие и сдался(лась) живьём! (Решимость: {RES}%)"),
        ("MOC_Msg_ResolveRead", "Решимость {PAWN}: {RES}% | Оружие: {WPN} | Репутация слова: {REP}"),
        ("MOC_Msg_JointSolo", "{PAWN} связан(а) в одиночку — подведите второго бойца ближе 6 клеток для захвата вдвоём."),
        ("MOC_Msg_SafeExit", "{PAWN} принял(а) безопасный выход! Репутация слова с {FACTION} выросла."),
        ("MOC_Msg_GuildAwakened", "{PAWN} прошёл(ла) ученичество Гильдии и официально зарегистрирован(а) (0 звёзд Совета)."),
        ("MOC_Msg_BloodFocusUsed", "{PAWN} пережил(а) запретный обряд крови ({AFF})! 3 дня тяжёлой отдачи."),
        ("MOC_Msg_RecoilEased", "Отдача пробуждения у {PAWN} сокращена на 1 игровой день."),
        ("MOC_Msg_PanelTriggered", "Пульт активировал разрешённых рунных узлов: {0}."),
        ("MOC_Msg_NoPrisoner", "На карте нет пленных для освобождения."),
        ("MOC_Msg_PrisonerParoled", "{PAWN} отпущен(а) живьём! Репутация слова с {FACTION} выросла."),
        ("MOC_Err_NoRecoil", "Пешка не страдает от отдачи пробуждения."),
        ("MOC_Council_BloodFocus", "{PAWN} совершил(а) запретный обряд с кровавым фокусом"),
        ("MOC_Gizmo_CycleFilter", "Фильтр: {0}"),
        ("MOC_Gizmo_CycleFilter_Desc", "Меняет, на кого срабатывает этот узел контура."),
        ("MOC_Gizmo_PulseNode", "Ручной пуск"),
        ("MOC_Gizmo_PulseNode_Desc", "Немедленно активировать этот узел контура."),
        ("MOC_Gizmo_WallPanelFire", "Запустить контур"),
        ("MOC_Gizmo_WallPanelFire_Desc", "Обычный колонист запускает все разрешённые руны в радиусе."),
        ("MOC_Gizmo_RotateMirror", "Поворот: {0}°"),
        ("MOC_Gizmo_MirrorMode", "Режим: {0}"),
        ("MOC_Gizmo_ParoleCaptive", "Отпустить пленного (+Реп)"),
        ("MOC_Gizmo_ParoleCaptive_Desc", "Безопасно освобождает пленного ради роста репутации слова у его фракции."),
        ("MOC_Gizmo_ConvertBioferrite", "Биоферрит -> Кристалл"),
        ("MOC_Gizmo_ConvertBioferrite_Desc", "Конвертирует 5 биоферрита в 1 чистый кристалл маны."),
    ]
    append_keyed(ROOT / "Languages" / "English" / "Keyed" / "Concordance_EN.xml", en_keys)
    append_keyed(ROOT / "Languages" / "Russian" / "Keyed" / "Concordance_RU.xml", ru_keys)

    # Russian DefInjected for Domains + V2 spells + DLC research + items + buildings + hediffs
    domain_ru = [
        ("MO_Spell_Restraint_ManaDomain.label", "Домен Маны: Белая зона"),
        ("MO_Spell_Bastion_ManaDomain.label", "Домен Маны: Железная цитадель"),
        ("MO_Spell_Alchemy_ManaDomain.label", "Домен Маны: Великий реактор"),
        ("MO_Spell_Gravity_ManaDomain.label", "Домен Маны: Нулевой горизонт"),
        ("MO_Spell_Mirage_ManaDomain.label", "Домен Маны: Зал зеркал"),
        ("MO_Spell_Runes_ManaDomain.label", "Домен Маны: Крепость на чертеже"),
        ("MO_Spell_Tether_ManaDomain.label", "Домен Маны: Паутина согласия"),
        ("MO_Spell_Dream_ManaDomain.label", "Домен Маны: Лабиринт грёз"),
        ("MO_Spell_Oath_ManaDomain.label", "Домен Маны: Зал свидетелей"),
        ("MO_Spell_Rift_ManaDomain.label", "Домен Маны: Шов реальности"),
    ]
    v2_spell_ru = [
        ("MOC_Spell_Restraint_ReadResolve.label", "прочесть решимость"),
        ("MOC_Spell_Restraint_WeaponJam.label", "узел на оружии"),
        ("MOC_Spell_Restraint_TetherAnchor.label", "удерживающий фал"),
        ("MOC_Spell_Restraint_OfferSurrender.label", "предложить сдачу"),
        ("MOC_Spell_Restraint_JointCapture.label", "захват вдвоём"),
        ("MOC_Spell_Restraint_ConvoyShield.label", "щит конвоя"),
        ("MOC_Spell_Restraint_FieldTriage.label", "перевязка на ходу"),
        ("MOC_Spell_Restraint_SafeExit.label", "безопасный выход"),
        ("MOC_Spell_Runes_NodeDoorBolt.label", "узел-затвор двери"),
        ("MOC_Spell_Runes_NodeFireRing.label", "пожарное кольцо"),
        ("MOC_Spell_Runes_NodeQuarantine.label", "карантинный порог"),
        ("MOC_Spell_Runes_ManualContourPulse.label", "ручной пуск контура"),
        ("MOC_Spell_Mirage_PlaceMirror.label", "поставить зеркальную грань"),
        ("MOC_Spell_Mirage_RefractedBeam.label", "преломлённый луч"),
        ("MOC_Spell_Mirage_SplitPrism.label", "расщепление луча"),
        ("MOC_Spell_Mirage_MatteScreen.label", "матовая грань"),
        ("MOC_Spell_Alchemy_TarStrip.label", "смоляная полоса"),
        ("MOC_Spell_Alchemy_TarEvaporate.label", "испарение смолы"),
        ("MOC_Spell_Alchemy_TarHarden.label", "отвердитель смолы"),
        ("MOC_Spell_Alchemy_AntidoteDepot.label", "депо-антидот"),
        ("MOC_Spell_Alchemy_Coagulant.label", "коагулянт"),
        ("MOC_Spell_Alchemy_BloodPurify.label", "очистка крови"),
        ("MOC_Spell_Alchemy_AcidPaste.label", "едкая паста"),
        ("MOC_Spell_Dream_ReadMark.label", "сонная метка"),
        ("MOC_Spell_Dream_WakingNightmare.label", "кошмар наяву"),
        ("MOC_Spell_Dream_FalseShout.label", "ложный окрик"),
        ("MOC_Spell_Dream_QuietNight.label", "тихая ночь"),
        ("MOC_Spell_Dream_BorrowWake.label", "бессонная вахта"),
        ("MOC_Spell_Oath_HoldGround.label", "обет: держать рубеж"),
        ("MOC_Spell_Oath_WorkOrder.label", "обет: руки мастера"),
        ("MOC_Spell_Oath_ManaLoan.label", "обет: аванс маны"),
        ("MOC_Spell_Bastion_MechConduit.label", "подпитка механоидов"),
    ]
    append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ManaOdyssey.SpellDef" / "Concordance_Spells_RU.xml", domain_ru + v2_spell_ru)

    append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ResearchTabDef" / "Concordance_ResearchTab_RU.xml", [
        ("MOC_Concordance_DLC.label", "Конкорданс II и DLC"),
    ])
    append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ResearchProjectDef" / "Concordance_Research_RU.xml", [
        ("MOC_GuildAwakening.label", "ученичество Гильдии и настой"),
        ("MOC_BloodFocusRites.label", "запретные кровавые фокусы"),
        ("MOC_ConvoyInfrastructure.label", "посты конвоя и переговоров"),
        ("MOC_ContourEngineering.label", "инженерия рунных контуров"),
        ("MOC_OpticalMirrorcraft.label", "оптика и грани зеркал"),
        ("MOC_FieldAlchemyV2.label", "перегонка и возврат тары"),
        ("MOC_DreamcraftPractice.label", "сновидческая практика"),
        ("MOC_ChargeArtefacts.label", "дежурные артефакты"),
        ("MOC_GrimoireHeritage.label", "пюпитры и наследие"),
        ("MOC_Royalty_PsyConcordance.label", "пси-мана резонанс (Royalty)"),
        ("MOC_Royalty_Scepter.label", "скипетр согласия (Royalty)"),
        ("MOC_Ideology_Rituals.label", "арканные проповеди (Ideology)"),
        ("MOC_Ideology_Enlightenment.label", "хартия просвещения (Ideology)"),
        ("MOC_Biotech_GeneArcana.label", "сплайсинг мана-генов (Biotech)"),
        ("MOC_Biotech_MechArcana.label", "аркана механоидов (Biotech)"),
        ("MOC_Anomaly_VoidContainment.label", "пустотное сдерживание (Anomaly)"),
        ("MOC_Anomaly_BioferriteMana.label", "биоферритовая мана (Anomaly)"),
        ("MOC_Odyssey_GravNavigation.label", "грав-навигация (Odyssey)"),
        ("MOC_Odyssey_StarwardForge.label", "звёздная ковка (Odyssey)"),
        ("MOC_Odyssey_AetherHull.label", "эфирные конденсаторы (Odyssey)"),
    ])
    append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ThingDef" / "Concordance_Things_RU.xml", [
        ("MOC_GuildApprenticePack.label", "пакет ученика Гильдии"),
        ("MOC_UnstableBloodFocus.label", "нестабильный кровавый фокус"),
        ("MOC_RecoilTonic.label", "настой против отдачи"),
        ("MOC_DreamCrystal.label", "кристалл записанного сна"),
        ("MOC_EmptyAmpoule.label", "пустая ампула"),
        ("MOC_Artefact_WatchWand.label", "перстень щита конвоя"),
        ("MOC_Artefact_DreamerLocket.label", "медальон сновидца"),
        ("MOC_Artefact_TruceBell.label", "колокольчик перемирия"),
        ("MOC_Staff_PsyConcord.label", "скипетр пси-согласия"),
        ("MOC_CharterOfEnlightenment.label", "хартия просвещения"),
        ("MOC_GeneSeal.label", "генная печать резонанса"),
        ("MOC_MechManaCell.label", "кондуит маны механоидов"),
        ("MOC_VoidTrueLens.label", "линза истинного зрения"),
        ("MOC_BioferriteManaCell.label", "биоферритовый элемент маны"),
        ("MOC_VacAlloyPlate.label", "арканный вакуум-сплав"),
        ("MOC_OdysseyCompass.label", "компас маны экспедиции"),
        ("MOC_OdysseyFlask.label", "крио-термос маны"),
        ("MOC_StarlightStaff.label", "звёздный посох Одиссеи"),
        ("MOC_ContourNode.label", "узел рунного контура"),
        ("MOC_TarPatch.label", "смоляная полоса"),
        ("MOC_MirrorFacet.label", "поворотная грань зеркала"),
        ("MOC_RuneWallPanel.label", "настенный пульт рун"),
        ("MOC_NegotiationTable.label", "стол переговоров"),
        ("MOC_BindingPost.label", "пост связывания"),
        ("MOC_OathLectern.label", "пюпитр обетов"),
        ("MOC_DreamcatcherHeadboard.label", "изголовье-ловец снов"),
        ("MOC_DreamCanopy.label", "балдахин грёз"),
        ("MOC_LightGuide.label", "оптический световод"),
        ("MOC_MemoryMirror.label", "зеркало памяти"),
        ("MOC_StillBench.label", "перегонный куб"),
        ("MOC_PsyConcordAltar.label", "алтарь пси-согласия"),
        ("MOC_SermonLectern.label", "кафедра проповеди"),
        ("MOC_MechManaCharger.label", "зарядчик механоидов"),
        ("MOC_GeneSplicer.label", "сплайсер мана-генов"),
        ("MOC_VoidContainmentPylon.label", "пилон пустотного сдерживания"),
        ("MOC_GravAnchorPylon.label", "грав-якорь стабилизатор"),
        ("MOC_VoidAetherCondenser.label", "эфирный конденсатор Одиссеи"),
        ("MOC_RiftBeacon.label", "экспедиционный маяк разлома"),
        ("MOC_StarlightLamp.label", "светильник звёздной пыли"),
    ])
    append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "HediffDef" / "Concordance_Hediffs_RU.xml", [
        ("MOC_GuildRegistered.label", "ученик Гильдии"),
        ("MOC_AwakeningRecoil.label", "отдача пробуждения"),
        ("MOC_WeaponJam.label", "заблокированный спуск"),
        ("MOC_Tethered.label", "удерживающий фал"),
        ("MOC_SurrenderOffer.label", "предложение сдачи"),
        ("MOC_Surrendering.label", "сдаётся живьём"),
        ("MOC_JointRestraint.label", "захват вдвоём"),
        ("MOC_ConvoyShield.label", "щит конвоя"),
        ("MOC_ConvoyPace.label", "шаг конвоира"),
        ("MOC_RefractionWindow.label", "окно преломления"),
        ("MOC_AntidoteDepot.label", "депо-антидот"),
        ("MOC_Coagulant.label", "коагулянт"),
        ("MOC_TarSlow.label", "алхимическая смола"),
        ("MOC_NightmareWaking.label", "кошмар наяву"),
        ("MOC_BorrowedWake.label", "бодрость в долг"),
        ("MOC_OathHold.label", "обет: держать рубеж"),
        ("MOC_OathWork.label", "обет: руки мастера"),
        ("MOC_OathManaLoan.label", "обет: аванс маны"),
        ("MOC_BrokenOath.label", "сорванный обет"),
        ("MOC_PsyConcordHarmony.label", "пси-мана гармония"),
        ("MOC_VoidMindAegis.label", "пустотная эгида разума"),
        ("MOC_OdysseyStabilized.label", "грав-стабилизация"),
    ])


def main():
    attach_v2_spells_to_trees()
    generate_v2_pngs()
    update_localization()
    print("Upgraded Concordance to V2 + full Cross-DLC (incl. Odyssey) successfully!")


if __name__ == "__main__":
    main()
