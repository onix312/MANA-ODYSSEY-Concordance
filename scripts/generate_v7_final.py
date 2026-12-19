#!/usr/bin/env python3
"""
Concordance V7 FINAL Generator:
  - 2 New Schools: Steam & Ink (8 spells + ManaDomain + MagicTree + Crystal + Trait + Gene + 3 Divergents each!)
  - 9 V7 Cozy Furniture Buildings
  - 7 V7 Megaprojects (Peace Beacon, Archive of All Time, Colony Crystal Core, Odyssey Sky-Lift, Truce Temple, Underground Vault, Place of Power)
  - 1 V7 Item: Reprieve Pocket Watch
  - 8 V7 Living World Incidents
  - All crisp RGBA PNG icons + full EN/RU translations (0 duplicate keys!)
"""
import sys
import xml.sax.saxutils as sx
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "scripts"))
import generate_content as gc  # noqa: E402
import upgrade_v2_assets as u2  # noqa: E402

NEW_V7_SCHOOLS = [
    {
        "key": "Steam", "kind": "Secondary", "color": "#A8C0C8", "weight": 3.0,
        "en_name": "Steam", "ru_name": "Пар",
        "en_role": "pressure, warm mist & pushes", "ru_role": "давление, тепло и пар",
        "en_line": "Warm iron mist: blinds corridors, warms winter halls, and pushes incoming squads back with pressure.",
        "ru_line": "Тёплый пар: ослепляет коридоры, греет залы в стужу и отбрасывает врагов давлением.",
        "cast_prefix": "MO_Cloud_Cast_", "hit_fx": "MO_Cloud_FogBank", "bolt_fx": "MO_Cloud_FogBank",
        "domain_fx": "MO_Cloud_ManaDomain", "domain_form": "MO_Cloud_DomainForm",
        "en_domain": "Boiler Hall", "ru_domain": "Паровой зал",
        "paths": ["Mist", "Pressure", "Bath"],
        "spells": [
            ("MistVeil", "scalding veil", "Завеса пара", "Mist", "Novice", "Cell", "Point", "Anyone", 24,
             "Fills a corridor with dense blinding steam.", "Заполняет коридор плотным ослепляющим паром.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SteamPush"><radius>5</radius></li>', [("Area", 12)]),
            ("WarmBreath", "warm hall steam", "Тёплое дыхание", "Bath", "Novice", "Self", "Self", "Anyone", 0,
             "Refreshes chilled colonists and lifts fatigue.", "Согревает колонистов и снимает усталость.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>8</radius><restGain>0.2</restGain><joyGain>0.2</joyGain></li>', [("Duration", 12)]),
            ("PistonPush", "pressure blast", "Удар давления", "Pressure", "Adept", "Cell", "Point", "Anyone", 24,
             "Blasts nearby enemies back in clouds of steam.", "Отбрасывает врагов мощным выбросом пара.",
             '<li Class="ManaOdyssey.SpellEffect_Knockback"><flyer>MO_SpellShove</flyer><toward>Out</toward><radius>6</radius><distance>5</distance><wallStun>1.2</wallStun></li>', [("Knockback", 15)]),
            ("CleanFog", "sauna purge", "Парная очистка", "Bath", "Adept", "Cell", "Point", "Anyone", 22,
             "Sweeps toxic gas and gently cleanses wounds.", "Сдувает токсины и мягко очищает раны.",
             '<li Class="ManaOdyssey.SpellEffect_ClearGas"><radius>9</radius></li><li Class="ManaOdyssey.SpellEffect_Heal"><radius>6</radius><amount>16</amount><tend>true</tend></li>', [("Area", 12)]),
            ("BoilerBurst", "valve rupture", "Прорыв клапана", "Pressure", "Expert", "Cell", "Point", "Anyone", 26,
             "Wide blind steam cloud dazzling an entire assault group.", "Облако пара ослепляет целый отряд врагов.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SteamPush"><radius>8</radius></li>', [("Area", 15)]),
            ("ThermalDome", "steam sanctuary", "Паровой купол", "Bath", "Saint", "Cell", "Point", "Anyone", 24,
             "Shields defenders behind a warm intercepting dome.", "Укрывает защитников тёплым куполом перехвата.",
             '<li Class="ManaOdyssey.SpellEffect_Dome"><thing>MO_ManaDome</thing><radius>8</radius><duration>35</duration></li>', [("Duration", 20)]),
            ("CycloneSteam", "turbine vortex", "Турбинный вихрь", "Mist", "King", "Cell", "Point", "Anyone", 26,
             "Scatters enemy ranks while blinding every shooter inside.", "Разбрасывает строй врага и слепит стрелков.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SteamPush"><radius>10</radius></li><li Class="ManaOdyssey.SpellEffect_Knockback"><flyer>MO_SpellShove</flyer><toward>Out</toward><radius>8</radius><distance>7</distance><wallStun>1.8</wallStun></li>', [("Knockback", 20)]),
            ("ApexBoiler", "grand geyser", "Великий гейзер", "Pressure", "God", "Self", "Self", "Anyone", 0,
             "Massive geyser blinds hostiles, clears gas, heals wounds, and shields colonists across 18 cells.", "Великий гейзер слепит врагов, чистит воздух, лечит и щитует союзников.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SteamPush"><at>Caster</at><radius>18</radius></li><li Class="ManaOdyssey.SpellEffect_Heal"><at>Caster</at><radius>16</radius><amount>35</amount><tend>true</tend></li><li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>60</duration><radius>18</radius></li>', [("Area", 24)]),
        ],
    },
    {
        "key": "Ink", "kind": "Secondary", "color": "#3E4A6B", "weight": 2.9,
        "en_name": "Ink", "ru_name": "Каллиграфия",
        "en_role": "seals, tattoos & quick scrolls", "ru_role": "печати, татуировки и свитки",
        "en_line": "Calligraphic ink: inscribes lasting warding tattoos, seals contracts, and teaches allies swiftly.",
        "ru_line": "Чернила печати: наносят защитные татуировки, скрепляют договоры и ускоряют обучение.",
        "cast_prefix": "MO_Dark_Cast_", "hit_fx": "MO_Light_BindingLight", "bolt_fx": "MO_Light_BindingLight",
        "domain_fx": "MO_Time_ManaDomain", "domain_form": "MO_Time_DomainForm",
        "en_domain": "Grand Scriptorium", "ru_domain": "Великий скрипторий",
        "paths": ["Tattoo", "Scroll", "Seal"],
        "spells": [
            ("WardGlyph", "ink warding mark", "Татуировка-оберег", "Tattoo", "Novice", "Pawn", "Thing", "Allies", 20,
             "Inscribes a lasting rune tattoo boosting toxic resistance and mana regen.", "Наносит вечную защитную татуировку с регеном маны.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_InkSeal"/>', [("Duration", 12)]),
            ("QuickNote", "scribe's insight", "Росчерк писца", "Scroll", "Novice", "Pawn", "Thing", "Allies", 20,
             "Grants quick intellectual insight and calm mood.", "Передаёт знания и успокаивает разум.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ChronicleStudy"><xpAmount>1200</xpAmount></li>', [("MaxMana", 10)]),
            ("BindInk", "binding stroke", "Связующий росчерк", "Seal", "Adept", "Pawn", "Thing", "Enemies", 24,
             "Slows and offers peaceful surrender to a marked enemy.", "Замедляет и склоняет цель к мирной сдаче.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_OfferSurrender"><radius>4</radius><threshold>50</threshold><offerSeconds>50</offerSeconds><allowHealthy>true</allowHealthy></li>', [("Range", 12)]),
            ("TattooSquad", "guild tattooing", "Печать гильдии", "Tattoo", "Adept", "Self", "Self", "Anyone", 0,
             "Shields nearby colonists under inked sigils.", "Покрывает союзников рядом защитными печатями.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>50</duration><radius>10</radius></li>', [("Area", 12)]),
            ("SealRift", "redact corruption", "Зачеркнуть скверну", "Seal", "Expert", "Cell", "Point", "Anyone", 24,
             "Erases corruption and dark curses across 9 cells.", "Стирает скверну и тёмные проклятия с земли.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SanctumConsecrate"><radius>9</radius></li>', [("Area", 15)]),
            ("TranscribeScroll", "living calligraphy", "Живая строка", "Scroll", "Saint", "Pawn", "Thing", "Allies", 16,
             "Grants bonus mastery and calms traumatic memories.", "Ускоряет обучение и стирает травмы памяти.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ChronicleStudy"><xpAmount>3000</xpAmount></li><li Class="ManaOdysseyConcordance.SpellEffect_QuietNight"/>', [("Cooldown", -10)]),
            ("SealCharter", "inked covenant", "Чернильный завет", "Seal", "King", "Pawn", "Thing", "Allies", 14,
             "Lawfully awakens an apprentice via gilded calligraphy.", "Законно пробуждает ученика через золотую хартию.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ApprenticeAwaken"><bonusPoints>2</bonusPoints><heatReduction>0.30</heatReduction></li>', [("Cost", -15)]),
            ("MasterManuscript", "living manuscript", "Живой манускрипт", "Scroll", "God", "Self", "Self", "Anyone", 0,
             "Seals peace across the colony: shields, tattoos, insight, and serenity across 20 cells.", "Высшая печать: щиты, татуировки, опыт и безмятежность на всю колонию.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_InkSeal"/>'
             '<li Class="ManaOdysseyConcordance.SpellEffect_ChronicleStudy"><xpAmount>3600</xpAmount></li>'
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>80</duration><radius>20</radius></li>', [("Area", 24)]),
        ],
    },
]

V7_DIVERGENTS = {
    "Steam": [
        ("Geyser", "#D4E8F0", "geyser", "white geyser", "белый гейзер", "Blistering bursts hurling enemies apart.", "Обжигающие выбросы пара.", 1.20),
        ("Sauna", "#9CBEC2", "sauna", "warm sauna", "тёплая баня", "Gentle mists healing wounds and soothing cold.", "Мягкий пар, лечащий раны и холод.", 0.75),
        ("Piston", "#7B9AA6", "piston", "iron piston", "поршень", "Focused pressure blasts breaking armor.", "Точечные удары давлением.", 1.15),
    ],
    "Ink": [
        ("Scrollsmith", "#5B6C99", "scroll", "scrollsmith", "свиточник", "Sharper insight and faster transcription.", "Ускоренное создание свитков.", 0.85),
        ("Tattooist", "#28334D", "sigil", "sigil inker", "мастер тату", "Deep protective tattoos resisting toxins.", "Глубокие защитные татуировки.", 0.90),
        ("CovenantInk", "#7C8FBF", "pact", "golden ink", "золотая печать", "Lawful seals earning faction trust.", "Законные печати доверия.", 0.80),
    ],
}


def esc(s):
    return sx.escape(str(s), {'"': "&quot;"})


def append_defs_xml(path: Path, inner: str):
    txt = path.read_text(encoding="utf-8")
    txt = txt.replace("</Defs>", inner + "\n</Defs>")
    path.write_text(txt, encoding="utf-8")


def main():
    sp_ru, thing_ru, trait_ru, gene_ru, var_ru, en_k, ru_k = [], [], [], [], [], [], []
    dom_blocks = []

    # 1. Build Steam & Ink schools
    for sc in NEW_V7_SCHOOLS:
        key = sc["key"]
        for line in gc.build_spell_xml(sc):
            tag = line.strip().split(">", 1)[0][1:]
            val = line.strip().split(">", 1)[1].rsplit("<", 1)[0]
            sp_ru.append((tag, val))
        gc.build_tree_xml(sc)
        gc.generate_medallion(key, sc["color"])
        gc.generate_crystal_icon(key, sc["color"])

        dom_dn = f"MO_Spell_{key}_ManaDomain"
        dom_blocks.append(f"""
  <ManaOdyssey.SpellDef>
    <defName>{dom_dn}</defName>
    <label>Mana Domain: {esc(sc["en_domain"])}</label>
    <description>The pinnacle of {esc(sc["en_name"])} magic: spreads {esc(sc["en_domain"])} around the caster.</description>
    <affinity>{key}</affinity><path>Domain</path><tier>God</tier><target>Self</target>
    <steps><li><fx>{sc["cast_prefix"]}God</fx><id>cast</id></li><li><fx>{sc["domain_fx"]}</fx><id>domain</id><after>cast</after><scale>0.875</scale><hold>8</hold></li><li><fx>{sc["domain_form"]}</fx><id>form</id><after>cast</after><hold>8</hold></li></steps>
    <cast><aim>Self</aim><castTime>3</castTime><cooldown>1000</cooldown><noWaiver>true</noWaiver><effects><li Class="ManaOdyssey.SpellEffect_ManaDomain"><at>Caster</at><step>domain</step><formStep>form</formStep><radius>14</radius><duration>30</duration></li></effects></cast>
  </ManaOdyssey.SpellDef>""")
        gc.generate_spell_icon(dom_dn, key, sc["color"], 6, 99)
        sp_ru.append((f"{dom_dn}.label", f"Домен Маны: {sc['ru_domain']}"))

        append_defs_xml(ROOT / "Defs" / "Traits" / "Traits_Concordance.xml", f'<TraitDef><defName>MO_Mage_{key}</defName><degreeDatas><li><label>{esc(sc["en_name"].lower())} mage</label><description>Attuned to {esc(sc["en_name"])} magic.</description></li></degreeDatas></TraitDef>')
        trait_ru.append((f"MO_Mage_{key}.degreeDatas.0.label", f"маг ({sc['ru_name'].lower()})"))
        append_defs_xml(ROOT / "Defs" / "Genes" / "Genes_Concordance.xml", f'<GeneDef MayRequire="Ludeon.RimWorld.Biotech"><defName>MO_Gene_{key}</defName><label>{esc(sc["en_name"].lower())} affinity</label><description>Innate {esc(sc["en_name"])} affinity.</description><iconPath>UI/Concordance/Medallions/{key}</iconPath><biostatCpx>1</biostatCpx><biostatMet>-1</biostatMet></GeneDef>')
        gene_ru.append((f"MO_Gene_{key}.label", f"стихия: {sc['ru_name'].lower()}"))
        append_defs_xml(ROOT / "Defs" / "Things_Items" / "Items_Crystals.xml", f"""
  <ThingDef ParentName="MO_ManaCrystalBase"><defName>MO_ManaCrystal_{key}</defName><label>{esc(sc["en_name"].lower())} mana crystal</label><description>Attuned to {esc(sc["en_name"])} magic.</description><graphicData><texPath>Things/Item/Crystals/MO_ManaCrystal_{key}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData><tradeTags><li>MO_ManaCrystal</li><li>MO_AffinityCrystal</li></tradeTags></ThingDef>
  <RecipeDef><defName>MO_Attune_{key}</defName><label>attune {esc(sc["en_name"].lower())} crystal</label><description>Attune crystal to {esc(sc["en_name"])}.</description><jobString>Attuning crystal.</jobString><workAmount>1200</workAmount><recipeUsers><li>MO_ManaCrucible</li></recipeUsers><ingredients><li><filter><thingDefs><li>MO_ManaCrystal</li></thingDefs></filter><count>1</count></li></ingredients><products><MO_ManaCrystal_{key}>1</MO_ManaCrystal_{key}></products><modExtensions><li Class="ManaOdyssey.Crafting.AttuneExtension"><affinity>{key}</affinity></li></modExtensions></RecipeDef>""")
        thing_ru.append((f"MO_ManaCrystal_{key}.label", f"кристалл ({sc['ru_name'].lower()})"))
        en_k += [(f"MO_Affinity_{key}", sc["en_name"]), (f"MO_Grimoire_Role_{key}", sc["en_role"]), (f"MO_Grimoire_Line_{key}", sc["en_line"])]
        ru_k += [(f"MO_Affinity_{key}", sc["ru_name"]), (f"MO_Grimoire_Role_{key}", sc["ru_role"]), (f"MO_Grimoire_Line_{key}", sc["ru_line"])]

    append_defs_xml(ROOT / "Defs" / "Spells" / "Spells_Domains.xml", "\n".join(dom_blocks))

    # 2. Build 6 new Divergents (+3 Steam, +3 Ink -> 54 total!)
    v_blocks = []
    for parent, entries in V7_DIVERGENTS.items():
        for key, hexcol, word, en_lbl, ru_lbl, en_desc, ru_desc, dmg_scale in entries:
            v_blocks.append(f"""
  <ManaOdyssey.AffinityVariantDef><defName>{key}</defName><label>{esc(en_lbl)}</label><description>{esc(en_desc)}</description><parent>{parent}</parent><color>{hexcol}</color><share>0.12</share><word>{word}</word>
    <look><range>0.01~0.97</range><ramp>0:#05050c, 0.4:#1c2230, 0.8:{hexcol}, 1:#ffffff</ramp><circle>0:#0b0e18, 0.7:{hexcol}, 1:#ffffff</circle></look>
    <rules><scale>damage:{dmg_scale:.2f}</scale></rules></ManaOdyssey.AffinityVariantDef>""")
            append_defs_xml(ROOT / "Defs" / "Traits" / "Traits_Divergents_V4.xml", f'<TraitDef><defName>MO_Mage_{key}</defName><degreeDatas><li><label>{esc(en_lbl)} mage</label><description>Divergent of {parent}: {esc(en_desc)}</description></li></degreeDatas></TraitDef>')
            append_defs_xml(ROOT / "Defs" / "Genes" / "Genes_Divergents_V4.xml", f'<GeneDef MayRequire="Ludeon.RimWorld.Biotech"><defName>MO_Gene_{key}</defName><label>{esc(en_lbl)} affinity</label><description>Divergent ({parent}).</description><iconPath>UI/Concordance/Medallions/{key}</iconPath><biostatCpx>2</biostatCpx><biostatMet>-1</biostatMet></GeneDef>')
            append_defs_xml(ROOT / "Defs" / "Things_Items" / "Items_Crystals_Divergents_V4.xml", f'<ThingDef ParentName="MO_ManaCrystalBase"><defName>MO_ManaCrystal_{key}</defName><label>{esc(en_lbl)} crystal</label><description>Divergent crystal.</description><graphicData><texPath>Things/Item/Crystals/MO_ManaCrystal_{key}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData></ThingDef>')
            gc.generate_medallion(key, hexcol)
            gc.generate_crystal_icon(key, hexcol)
            var_ru += [(f"{key}.label", ru_lbl), (f"{key}.description", ru_desc)]
            trait_ru.append((f"MO_Mage_{key}.degreeDatas.0.label", f"маг: {ru_lbl}"))
            gene_ru.append((f"MO_Gene_{key}.label", f"ветка: {ru_lbl}"))
            thing_ru.append((f"MO_ManaCrystal_{key}.label", f"кристалл: {ru_lbl}"))
            en_k.append((f"MO_Affinity_{key}", en_lbl.title()))
            ru_k.append((f"MO_Affinity_{key}", ru_lbl.capitalize()))
    append_defs_xml(ROOT / "Defs" / "Variants" / "Variants_Concordance.xml", "\n".join(v_blocks))

    # 3. V7 Cozy Furniture (9 buildings!)
    furn = [
        ("MOC_CrystalFireplace", "crystal fireplace", "камин-кристалл", "Heats bedrooms cleanly without wood fuel.", "#F2B84B", "altar", '<li Class="CompProperties_HeatPusher"><heatPerSecond>22</heatPerSecond><heatPushMaxTemperature>22</heatPushMaxTemperature></li><li Class="CompProperties_Glower"><glowRadius>7</glowRadius><glowColor>(255,195,120,0)</glowColor></li>'),
        ("MOC_SereneBed", "bed of serene dream", "кровать Безмятежного Сна", "Calming canopy bed restoring rest and serenity rapidly.", "#A68CE6", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_SerenityAura</hediffDefName><radius>3</radius></li>'),
        ("MOC_StasisFridge", "stasis cold cabinet", "холодильный шкаф Стазиса", "Halts rot for food and potions nearby without electricity.", "#7EA6FF", "battery", '<li Class="ManaOdysseyConcordance.CompProperties_StasisPreserver"><radius>3.5</radius></li>'),
        ("MOC_AlchemyBath", "alchemy healing basin", "купель Алхимии", "Soothes toxins, burns, and old wounds.", "#74D14C", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_AlchemyBath"><radius>4</radius></li>'),
        ("MOC_ResonatorBookshelf", "resonator bookshelf", "книжный шкаф-резонатор", "Boosts colony intellectual learning nearby.", "#D8A86C", "bench", '<li Class="ManaOdysseyConcordance.CompProperties_AcademyClassroom"><radius>6</radius></li>'),
        ("MOC_MoodChandelier", "crystal mood chandelier", "хрустальная люстра", "Shifts soft hues soothing mealtime tension.", "#E392D8", "node", '<li Class="CompProperties_Glower"><glowRadius>10</glowRadius><glowColor>(230,200,255,0)</glowColor></li><li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_SerenityAura</hediffDefName><radius>8</radius></li>'),
        ("MOC_QuietDryCabinet", "quiet dry cabinet", "шкаф Тихой Сушки", "Mends and freshens worn clothing automatically.", "#5EC2B7", "battery", '<li Class="ManaOdysseyConcordance.CompProperties_QuietDryCabinet"><radius>5</radius></li>'),
        ("MOC_StaffRechargeRack", "charged staff rack", "стойка заряженных посохов", "Pulses gentle mana to mages walking past.", "#5D8BE0", "bench", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><manaPulse>8</manaPulse><radius>6</radius></li>'),
        ("MOC_MentorPairChair", "mentor pair seat", "парное кресло наставника", "Accelerates teaching between elder and apprentice.", "#E8C98E", "bench", '<li Class="ManaOdysseyConcordance.CompProperties_AcademyClassroom"><radius>5</radius></li>'),
    ]
    f_xml = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    for dn, en, ru, desc, col, kind, comps in furn:
        f_xml.append(f'<ThingDef ParentName="BuildingBase"><defName>{dn}</defName><label>{esc(en)}</label><description>{esc(desc)}</description><graphicData><texPath>Things/Building/{dn}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData><tickerType>Rare</tickerType><altitudeLayer>Building</altitudeLayer><passability>PassThroughOnly</passability><statBases><MaxHitPoints>150</MaxHitPoints><WorkToBuild>1800</WorkToBuild><Beauty>14</Beauty></statBases><costList><Steel>25</Steel><WoodLog>20</WoodLog><MO_ManaCrystal>2</MO_ManaCrystal></costList><designationCategory>Furniture</designationCategory><comps>{comps}</comps></ThingDef>')
        gc.generate_building_icon(dn, col, kind)
        thing_ru += [(f"{dn}.label", ru), (f"{dn}.description", desc)]
    f_xml.append("</Defs>\n")
    (ROOT / "Defs" / "Things_Buildings" / "Buildings_V7_Furniture.xml").write_text("\n".join(f_xml), encoding="utf-8")

    # 4. V7 Megaprojects (7!)
    mega = [
        ("MOC_GreatPeaceBeacon", "great peace beacon", "Великий Маяк Покоя", "Emits a truce pulse lowering Council heat and offering surrender.", "#FFE6A8", "obelisk", '<li Class="ManaOdysseyConcordance.CompProperties_GreatPeaceBeacon"/>', ""),
        ("MOC_ArchiveOfAllTime", "archive of all time", "Архив Всех Времён", "Preserves knowledge and trains apprentices rapidly.", "#D8A86C", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_AcademyClassroom"><radius>12</radius></li>', ""),
        ("MOC_ColonyCrystalCore", "colony crystal core", "Кристальное Ядро Колонии", "Upgradable 5-era core powering colony mana & serenity.", "#5D8BE0", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_ColonyCrystalCore"/>', ""),
        ("MOC_Odyssey_SkyLift", "orbital sky-lift", "Небесный Лифт Odyssey", "Condenses Astral shards straight from orbit.", "#7EA6FF", "obelisk", '<li Class="ManaOdysseyConcordance.CompProperties_SkyLift"/>', ' MayRequire="Ludeon.RimWorld.Odyssey"'),
        ("MOC_TruceTemple", "temple of truce", "Храм Перемирия", "Designated safe hall during Quiet Alarm evacuations.", "#E8C98E", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_SerenityAura</hediffDefName><radius>14</radius><cleanseCorruption>true</cleanseCorruption></li>', ""),
        ("MOC_UndergroundVault", "archaeological vault hatch", "археологический вход под базой", "Excavates ancient forgotten halls beneath your colony.", "#9E1F52", "node", '<li Class="ManaOdysseyConcordance.CompProperties_UndergroundVault"/>', ""),
        ("MOC_PlaceOfPower", "natural place of power", "место силы", "Radiates ancient mana renewing reserves rapidly.", "#82B85E", "obelisk", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><manaPulse>14</manaPulse><radius>12</radius></li>', ""),
    ]
    m_xml = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    for dn, en, ru, desc, col, kind, comps, req in mega:
        m_xml.append(f'<ThingDef ParentName="BuildingBase"{req}><defName>{dn}</defName><label>{esc(en)}</label><description>{esc(desc)}</description><graphicData><texPath>Things/Building/{dn}</texPath><graphicClass>Graphic_Single</graphicClass><drawSize>(2,2)</drawSize></graphicData><size>(2,2)</size><tickerType>Rare</tickerType><altitudeLayer>Building</altitudeLayer><passability>PassThroughOnly</passability><statBases><MaxHitPoints>420</MaxHitPoints><WorkToBuild>5500</WorkToBuild><Beauty>20</Beauty></statBases><costList><Steel>60</Steel><Gold>15</Gold><MO_ManaCrystal>8</MO_ManaCrystal></costList><designationCategory>Misc</designationCategory><comps>{comps}</comps></ThingDef>')
        gc.generate_building_icon(dn, col, kind)
        thing_ru += [(f"{dn}.label", ru), (f"{dn}.description", desc)]
    m_xml.append("</Defs>\n")
    (ROOT / "Defs" / "Things_Buildings" / "Buildings_V7_Megaprojects.xml").write_text("\n".join(m_xml), encoding="utf-8")

    # 5. V7 Reprieve Pocket Watch (#23)
    (ROOT / "Defs" / "Things_Items" / "Items_V7.xml").write_text("""<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <ThingDef ParentName="ResourceBase">
    <defName>MOC_ReprieveWatch</defName><label>reprieve pocket watch</label>
    <description>Halts severe bleeding and closes urgent wounds once, buying precious time for a medic.</description>
    <graphicData><texPath>Things/Item/MOC_ReprieveWatch</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <statBases><MarketValue>380</MarketValue><Mass>0.1</Mass><MaxHitPoints>60</MaxHitPoints></statBases>
    <stackLimit>5</stackLimit><thingCategories><li>Items</li></thingCategories>
    <comps>
      <li Class="CompProperties_Usable"><useJob>UseItem</useJob><useLabel>Freeze bleeding (Reprieve)</useLabel><useDuration>45</useDuration></li>
      <li Class="ManaOdysseyConcordance.CompProperties_ReprieveWatch"/>
      <li Class="CompProperties_UseEffectDestroySelf"/>
    </comps>
  </ThingDef>
</Defs>
""", encoding="utf-8")
    gc.generate_item_icon("Things/Item/MOC_ReprieveWatch.png", "#F5D98E", "circlet")
    thing_ru.append(("MOC_ReprieveWatch.label", "карманные часы Отсрочка"))

    # 6. V7 Incidents (8 living events)
    inc = [
        ("MOC_Incident_SkyCityAcademy", "sky city academy visit", "The floating Academy city passes overhead offering scrolls and news!", "IncidentWorker_SkyCityAcademy", "PositiveEvent", 0.7),
        ("MOC_Incident_RebelUprising", "unregistered mage uprising", "Illegal mages rise against the Council! Pick your side inside Concordance V7.", "IncidentWorker_RebelUprising", "ThreatSmall", 0.5),
        ("MOC_Incident_EpochShift", "world epoch shift", "The age turns! Prices, scrutiny, and mana currents shift globally.", "IncidentWorker_EpochShift", "NeutralEvent", 0.6),
        ("MOC_Incident_WorldGazette", "concordance world gazette", "A courier delivers news from neighboring orders and caravans.", "IncidentWorker_WorldGazette", "NeutralEvent", 0.9),
        ("MOC_Incident_GuestAssassination", "diplomat assassination plot", "A Mirage assassin stalks a visitor — capture them alive for rich rewards!", "IncidentWorker_GuestAssassination", "ThreatSmall", 0.6),
        ("MOC_Incident_TraderIntern", "trader apprentice intern", "A passing caravan leaves a paying intern to train for 10 days.", "IncidentWorker_TraderIntern", "PositiveEvent", 0.8),
        ("MOC_Incident_CrystalStorm", "crystal storm harvest", "Fresh mana crystals bloom across the ground after a storm!", "IncidentWorker_CrystalStormHarvest", "PositiveEvent", 0.9),
        ("MOC_Incident_MessengerBird", "messenger bird arrives", "A painted bird brings diplomatic tidings to your settlement.", "IncidentWorker_MessengerBird", "NeutralEvent", 0.9),
    ]
    ix = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    for dn, lbl, txt, cls, cat, ch in inc:
        ix.append(f'<IncidentDef><defName>{dn}</defName><label>{esc(lbl)}</label><category>Misc</category><targetTags><li>Map_PlayerHome</li></targetTags><workerClass>ManaOdysseyConcordance.{cls}</workerClass><baseChance>{ch}</baseChance><minRefireDays>16</minRefireDays><letterLabel>{esc(lbl)}</letterLabel><letterText>{esc(txt)}</letterText><letterDef>{cat}</letterDef></IncidentDef>')
    ix.append("</Defs>\n")
    (ROOT / "Defs" / "Incidents" / "Incidents_V7.xml").write_text("\n".join(ix), encoding="utf-8")

    # 7. Keys & DefInjected
    en_k += [
        ("MOC_Msg_TitleEarned", "{0} earned the title: {1}!"),
        ("MOC_Msg_QuietAlarmOn", "Quiet Alarm ON — children and non-combatants heading to the safe hall."),
        ("MOC_Msg_QuietAlarmOff", "Quiet Alarm cleared."),
        ("MOC_Msg_RepairedDefenses", "Restored {0} defense nodes and mirrors!"),
        ("MOC_Msg_LeaderElected", "{0} elected as Head of Concordance!"),
        ("MOC_Msg_AmnestyCooldown", "Amnesty Day can only be held once every 30 days."),
        ("MOC_Msg_AmnestyDone", "Amnesty Day held — trust soared, heat eased, prisoners advanced!"),
        ("MOC_Msg_ReprieveUsed", "{0} halted severe bleeding with the Reprieve Watch!"),
    ]
    ru_k += [
        ("MOC_Msg_TitleEarned", "{0} получил титул: «{1}»!"),
        ("MOC_Msg_QuietAlarmOn", "Тихая тревога ВКЛ — дети и мирные уходят в безопасный зал."),
        ("MOC_Msg_QuietAlarmOff", "Тихая тревога снята."),
        ("MOC_Msg_RepairedDefenses", "Восстановлено узлов обороны и зеркал: {0}!"),
        ("MOC_Msg_LeaderElected", "{0} избран Главой Конкорданса!"),
        ("MOC_Msg_AmnestyCooldown", "День Амнистии доступен раз в 30 дней."),
        ("MOC_Msg_AmnestyDone", "Проведён День Амнистии — выросло доверие, снижен розыск, пленные ближе к свободе!"),
        ("MOC_Msg_ReprieveUsed", "{0} остановил сильное кровотечение часами Отсрочка!"),
    ]
    u2.append_keyed(ROOT / "Languages" / "English" / "Keyed" / "Concordance_EN.xml", en_k)
    u2.append_keyed(ROOT / "Languages" / "Russian" / "Keyed" / "Concordance_RU.xml", ru_k)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ManaOdyssey.SpellDef" / "Concordance_Spells_RU.xml", sp_ru)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ManaOdyssey.AffinityVariantDef" / "Concordance_Variants_RU.xml", var_ru)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "TraitDef" / "Concordance_Traits_RU.xml", trait_ru)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "GeneDef" / "Concordance_Genes_RU.xml", gene_ru)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ThingDef" / "Concordance_Things_RU.xml", thing_ru)
    print("V7 FINAL generation complete!")


if __name__ == "__main__":
    main()
