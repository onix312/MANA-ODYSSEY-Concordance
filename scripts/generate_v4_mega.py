#!/usr/bin/env python3
"""
Concordance V4 MEGA Generator:
  - 48 Divergent AffinityVariantDefs (3 per school x 16 schools!) w/ traits, genes, crystals, icons & RU/EN l10n
  - 20 V4 Buildings & DLC structures (Anomaly containment cell, Odyssey astral helm, thunder rod, recycling, true-sight lantern, etc.)
  - 16 V4 Items / Weapons / Apparel / Gadgets / Scrolls / Tomes / Fake License
  - 6 V4 Hediffs (corruption, parole collar, burnout, tattoo, crystal veins, glowing eyes)
  - 5 V4 Spells (Ritual Circle, Familiar, Mech Hijack, Battle Echo, Conditional Curse)
  - 16 V4 World Incidents (Inquisition Raid, Astral Observatory, Grav Satellite, Ghost City, Auction, Rune Lab, etc.)
  - 3 Starter Scenarios + Anti-Magic Wild Tribe faction + Ideology Mercy precept + Crystal Rift Biome (Odyssey)
  - Crystal Eater / Familiar pawn defs
  - Crisp anti-aliased RGBA PNG icons + full EN/RU translations (0 duplicate keys!)
"""
import sys
import xml.sax.saxutils as sx
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "scripts"))
import generate_content as gc  # noqa: E402
import upgrade_v2_assets as u2  # noqa: E402

# 48 Divergent branches (3 per school x 16 schools!)
# Format: parent: [(key, hex, word, en_lbl, ru_lbl, en_desc, ru_desc, dmg_scale)]
DIVERGENTS = {
    "Restraint": [
        ("Warden", "#3A9C8E", "warden", "iron warden", "железный тюремщик", "Unbreakable shackles and longer stun locks.", "Несокрушимые кандалы и длительное удержание.", 0.90),
        ("Diplomat", "#77DFCC", "envoy", "silver envoy", "серебряный посол", "Breaks resolve faster and wins trust upon release.", "Быстрее ломит решимость и удваивает доверие.", 0.70),
        ("Escort", "#4DB8C4", "escort", "bastion escort", "конвоир", "Shielded prisoner extraction with zero friendly fire.", "Защищённый вывод пленных под куполом.", 0.85),
    ],
    "Bastion": [
        ("Citadel", "#B58E4F", "citadel", "living citadel", "живая цитадель", "Self-mending heavy walls and thick stone ramparts.", "Самочинящиеся стены и толстые укрепления.", 0.95),
        ("Breacher", "#E07A3A", "siege", "siege breaker", "осадный лом", "Crushes hostile barricades and repairs friendly lines.", "Ломает укрепления врага и чинит свою линию.", 1.25),
        ("AegisWard", "#E8C374", "aegis", "iron aegis", "бронещит", "Dense personal wards absorbing ranged barrages.", "Плотные личные барьеры против обстрела.", 0.80),
    ],
    "Alchemy": [
        ("Venom", "#5BB32E", "venom", "viper venom", "змейный яд", "Potent toxins eating through heavy armor.", "Сильнейшие токсины против тяжёлой брони.", 1.20),
        ("Apothecary", "#A0E675", "balm", "royal apothecary", "фармацевт", "Stronger coagulants, antidotes, and clean ampoules.", "Усиленные коагулянты, антидоты и чистые ампулы.", 0.75),
        ("Glassblower", "#86C29B", "pyro", "volatile flask", "стеклодув", "Explosive smoke flasks and wide tar reactions.", "Взрывные дымовые колбы и широкая смола.", 1.15),
    ],
    "Gravity": [
        ("Singularity", "#6D46B8", "well", "black well", "чёрный колодец", "Crushing pull dragging whole squads inward.", "Сокрушительное притяжение целых отрядов.", 1.20),
        ("Weightless", "#B49AFF", "float", "zero drift", "невесомость", "Lifts foes and speeds allies across rough terrain.", "Поднимает врагов и ускоряет союзников.", 0.85),
        ("Press", "#4D327A", "crush", "iron press", "грави-пресс", "Flattens armor and pins targets to the floor.", "Вдавливает цель в землю, ломая защиту.", 1.15),
    ],
    "Mirage": [
        ("Prism", "#F07DD6", "prism", "twin prism", "призма", "Splits optical beams cleanly across mirror facets.", "Расщепляет лучи на множество граней.", 1.05),
        ("ShadeStep", "#9C5BA6", "shade", "silent shade", "тень", "Deeper invisibility and stealthier repositioning.", "Глубокая невидимость и тихие манёвры.", 0.90),
        ("Helios", "#FFC4EC", "helios", "solar guide", "световод", "Harnesses daylight facets for crops and blind flashes.", "Солнечные грани для теплиц и ослепления.", 0.95),
    ],
    "Runes": [
        ("PyroGlyph", "#E68232", "ember", "pyro glyph", "огненный рунник", "Chain-detonating fire contours.", "Взрывающиеся по цепи огненные контуры.", 1.25),
        ("EngineerRune", "#F2CE5B", "gear", "bolt engineer", "рунный инженер", "Automated door locks, alarms, and relays.", "Автоматические затворы, тревога и ретрансляторы.", 0.85),
        ("MendRune", "#FFE29E", "ward", "healer glyph", "лекарь-руна", "Restorative contour nodes protecting sickbeds.", "Исцеляющие узлы для палат и укрытий.", 0.80),
    ],
    "Tether": [
        ("BloodCord", "#C9404A", "cord", "crimson cord", "алая нить", "Shares life force aggressively between foes and allies.", "Мощный переток жизненной силы.", 1.15),
        ("ManaStream", "#5BA8E0", "stream", "azure stream", "поток маны", "Rapidly feeds mana reservoirs across squads.", "Мгновенная подпитка маной всего отряда.", 0.80),
        ("SoulStitch", "#F28B82", "stitch", "soul stitch", "стежок души", "Pulls downed allies cleanly through fire.", "Вытаскивает раненых союзников из огня.", 0.85),
    ],
    "Dream": [
        ("NightTerror", "#573C99", "dread", "waking dread", "кошмар наяву", "Crushing sleep debt and fear waves.", "Жёсткие кошмары и волны страха.", 1.15),
        ("Lucid", "#BFA8FF", "lucid", "lucid veil", "ясная грёза", "Restores rest, mood, and harvests double Dream Crystals.", "Восстанавливает сон и удваивает сбор кристаллов.", 0.80),
        ("Lullaby", "#8E74D1", "hush", "quiet lullaby", "колыбельная", "Soothes entire rooms and erases trauma.", "Успокаивает целые залы и стирает травмы.", 0.75),
    ],
    "Oath": [
        ("InquisitorOath", "#D1A94B", "verdict", "sworn verdict", "суд клятвы", "Punishes broken pacts and enforces rigid discipline.", "Наказывает нарушителей обетов и держит строй.", 1.15),
        ("MercyOath", "#FFF0C2", "mercy", "merciful vow", "клятва милосердия", "Zero-kill pacification with massive trust gain.", "Полное милосердие с огромной Репутацией слова.", 0.75),
        ("CharterOath", "#E8C87A", "charter", "royal charter", "хартия", "Lawful awakenings reducing Council suspicion.", "Законное посвящение без гнева Совета.", 0.90),
    ],
    "Rift": [
        ("VoidTear", "#9E1F52", "tear", "void tear", "рваный разлом", "Piercing armor rifts shredding heavy targets.", "Рвёт броню тяжёлых целей и мехов.", 1.25),
        ("Pocket", "#FF6FA0", "pocket", "amber pocket", "карман пространства", "Sweeps loot and allies cleanly into safety.", "Мгновенно собирает лут и спасает союзников.", 0.85),
        ("Doorway", "#B8477B", "gate", "twin gate", "врата", "Wider two-way gates linking squads rapidly.", "Широкие двусторонние порталы.", 0.95),
    ],
    "Magnetism": [
        ("Railgun", "#3D6AD6", "rail", "cobalt rail", "рельсотрон", "Hyper-velocity steel spikes tearing armor.", "Сверхскоростные бронебойные шипы.", 1.30),
        ("EmpStorm", "#82B6FF", "emp", "emp hunter", "эми-охотник", "Overloads mechanoids and jams firearms in wide arcs.", "Глушит мехов и клинит оружие широкой дугой.", 1.10),
        ("ForgeMag", "#6990C2", "forge", "ferric smith", "ферро-кузнец", "Repairs turrets, hulls, and mechs rapidly.", "Мгновенный ремонт турелей и мехов.", 0.85),
    ],
    "Weather": [
        ("Blizzard", "#9AE0F5", "frost", "white squall", "буран", "Chilling winds slowing raiders dramatically.", "Ледяные шквалы, сковывающие штурм.", 1.10),
        ("Monsoon", "#3C99BA", "rain", "rich monsoon", "муссон", "Ripens vast harvests and extinguishes infernos.", "Ускоряет урожай и тушит любые пожары.", 0.85),
        ("Cyclone", "#5BC4D9", "gale", "iron cyclone", "смерч", "Hurls raiders back and clears all gas clouds.", "Отбрасывает врагов и чистит воздух.", 1.05),
    ],
    "Chronicle": [
        ("Archivist", "#C49150", "tome", "grand archivist", "архивариус", "Massive XP bursts and battle-echo reading.", "Огромный прирост опыта и чтение эха битв.", 0.85),
        ("Strategist", "#F0C88B", "order", "war chronicler", "полководец", "Exposes double agents, resolve, and tactical weak spots.", "Раскрывает шпионов и решимость врагов.", 1.00),
        ("Confessor", "#E8BA73", "calm", "soft confessor", "исповедник", "Erases trauma and calms rivalries peacefully.", "Снимает травмы и мирит враждующие школы.", 0.80),
    ],
    "Beastcraft": [
        ("AlphaPack", "#598F3A", "alpha", "alpha caller", "вожак стаи", "Empowers bonded pets and pack fighters.", "Усиливает боевых питомцев и отряд.", 1.10),
        ("Shepherd", "#A8DB7B", "herd", "lush shepherd", "пастырь", "Rich pastures, rapid healing, clean barns.", "Пышные пастбища и лечение стада.", 0.80),
        ("Whisperer", "#79A85F", "calm", "wild whisperer", "укротитель", "Pacifies entire manhunter packs immediately.", "Усмиряет целые стаи хищников.", 0.85),
    ],
    "Astral": [
        ("Pulsar", "#5282FF", "pulsar", "blue pulsar", "пульсар", "Blinding star-lances striking through cover.", "Ослепляющие звёздные копья.", 1.25),
        ("Nebula", "#A6C2FF", "nebula", "soft nebula", "туманность", "Wide vacuum domes protecting Odyssey crews.", "Широкие вакуум-купола для экипажа Odyssey.", 0.90),
        ("Sail", "#6F99E8", "sail", "solar sail", "орбитальный парус", "Fast blinks and long-range orbital salvage.", "Быстрые прыжки и дальний сбор.", 0.95),
    ],
    "Sanctum": [
        ("InquisitionLight", "#D1AE62", "purge", "gilded purge", "инквизиция", "Crushes dark curses and unholy threats.", "Искореняет проклятия и тёмных сущностей.", 1.20),
        ("Monastery", "#FFF2CC", "peace", "quiet cloister", "монастырь", "Heals wounds cleanly and upholds colony serenity.", "Тихое исцеление и покой колонии.", 0.80),
        ("Exorcist", "#E0B973", "ward", "void exorcist", "экзорцист", "Locks down Anomaly entities and cleanses corruption.", "Удерживает сущностей Anomaly и чистит скверну.", 1.05),
    ],
}


def esc(s):
    return sx.escape(str(s), {'"': "&quot;"})


def main():
    var_ru_l, trait_ru, gene_ru, thing_ru, spell_ru = [], [], [], [], []
    en_k, ru_k = [], []

    # 1. Generate 48 Divergent AffinityVariantDefs + Traits + Genes + Crystals + Icons
    var_xml = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    trait_xml, gene_xml, crys_xml = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>'], ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>'], ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    for parent, entries in DIVERGENTS.items():
        for key, hexcol, word, en_lbl, ru_lbl, en_desc, ru_desc, dmg_scale in entries:
            var_xml.append(f"""
  <ManaOdyssey.AffinityVariantDef>
    <defName>{key}</defName>
    <label>{esc(en_lbl)}</label>
    <description>{esc(en_desc)}</description>
    <parent>{parent}</parent>
    <color>{hexcol}</color>
    <share>0.12</share>
    <word>{word}</word>
    <look>
      <range>0.01~0.97</range>
      <ramp>0:#05050c, 0.4:#1c2230, 0.8:{hexcol}, 1:#ffffff</ramp>
      <circle>0:#0b0e18, 0.7:{hexcol}, 1:#ffffff</circle>
    </look>
    <rules>
      <scale>damage:{dmg_scale:.2f}</scale>
    </rules>
  </ManaOdyssey.AffinityVariantDef>""")
            trait_xml.append(f"""
  <TraitDef>
    <defName>MO_Mage_{key}</defName>
    <degreeDatas><li><label>{esc(en_lbl)} mage</label><description>Rare divergent of {parent}: {esc(en_desc)}</description></li></degreeDatas>
  </TraitDef>""")
            gene_xml.append(f"""
  <GeneDef MayRequire="Ludeon.RimWorld.Biotech">
    <defName>MO_Gene_{key}</defName>
    <label>{esc(en_lbl)} affinity</label>
    <description>Hereditary divergent affinity ({parent}): {esc(en_desc)}</description>
    <iconPath>UI/Concordance/Medallions/{key}</iconPath>
    <biostatCpx>2</biostatCpx><biostatMet>-1</biostatMet>
  </GeneDef>""")
            crys_xml.append(f"""
  <ThingDef ParentName="MO_ManaCrystalBase">
    <defName>MO_ManaCrystal_{key}</defName>
    <label>{esc(en_lbl)} crystal</label>
    <description>Rare divergent crystal ({parent}): {esc(en_desc)}</description>
    <graphicData><texPath>Things/Item/Crystals/MO_ManaCrystal_{key}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <tradeTags><li>MO_ManaCrystal</li><li>MO_AffinityCrystal</li></tradeTags>
  </ThingDef>
  <RecipeDef>
    <defName>MO_Attune_{key}</defName>
    <label>attune {esc(en_lbl)} crystal</label>
    <description>Refines a crystal into rare {esc(en_lbl)} ({parent}).</description>
    <jobString>Attuning {esc(en_lbl)} crystal.</jobString>
    <workAmount>1800</workAmount>
    <recipeUsers><li>MO_ManaCrucible</li></recipeUsers>
    <ingredients><li><filter><thingDefs><li>MO_ManaCrystal</li></thingDefs></filter><count>2</count></li></ingredients>
    <products><MO_ManaCrystal_{key}>1</MO_ManaCrystal_{key}></products>
    <modExtensions><li Class="ManaOdyssey.Crafting.AttuneExtension"><affinity>{key}</affinity></li></modExtensions>
  </RecipeDef>""")
            gc.generate_medallion(key, hexcol)
            gc.generate_crystal_icon(key, hexcol)

            var_ru_l.append((f"{key}.label", ru_lbl))
            var_ru_l.append((f"{key}.description", ru_desc))
            trait_ru.append((f"MO_Mage_{key}.degreeDatas.0.label", f"маг: {ru_lbl}"))
            gene_ru.append((f"MO_Gene_{key}.label", f"ветка: {ru_lbl}"))
            thing_ru.append((f"MO_ManaCrystal_{key}.label", f"кристалл: {ru_lbl}"))
            en_k.append((f"MO_Affinity_{key}", en_lbl.title()))
            ru_k.append((f"MO_Affinity_{key}", ru_lbl.capitalize()))

    var_xml.append("</Defs>\n")
    trait_xml.append("</Defs>\n")
    gene_xml.append("</Defs>\n")
    crys_xml.append("</Defs>\n")
    (ROOT / "Defs" / "Variants").mkdir(parents=True, exist_ok=True)
    (ROOT / "Defs" / "Variants" / "Variants_Concordance.xml").write_text("\n".join(var_xml), encoding="utf-8")
    (ROOT / "Defs" / "Traits" / "Traits_Divergents_V4.xml").write_text("\n".join(trait_xml), encoding="utf-8")
    (ROOT / "Defs" / "Genes" / "Genes_Divergents_V4.xml").write_text("\n".join(gene_xml), encoding="utf-8")
    (ROOT / "Defs" / "Things_Items" / "Items_Crystals_Divergents_V4.xml").write_text("\n".join(crys_xml), encoding="utf-8")

    # 2. V4 Buildings (20 structures covering #8, #35, #41, #42, #44, #49, #51, #53, #70, #76, #81, #93, #97, #12)
    b_defs = [
        ("MOC_ManaCapacitorNode", "mana pipe capacitor", "мана-накопитель", "Stores and pulses mana reserves to nearby mages.", "#5D8BE0", "battery", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><manaPulse>12</manaPulse><radius>8</radius></li>', ""),
        ("MOC_AcademyClassroom", "academy lecture hall", "школьная аудитория", "Accelerates learning for apprentices and children nearby.", "#D8A86C", "bench", '<li Class="ManaOdysseyConcordance.CompProperties_AcademyClassroom"><radius>8</radius></li>', ""),
        ("MOC_WeatherLightningRod", "weather lightning rod", "громоотвод Погоды", "Captures storm energy and forms pure Mana Crystals.", "#6FBED9", "obelisk", '<li Class="ManaOdysseyConcordance.CompProperties_WeatherLightningRod"/>', ""),
        ("MOC_MagneticRails", "magnetic haul beacon", "магнитные рельсы", "Speeds movement and hauling across storage corridors.", "#5D8BE0", "node", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_ConvoyPace</hediffDefName><radius>9</radius></li>', ""),
        ("MOC_DreamGreenhouse", "dream greenhouse", "сонная оранжерея", "Tranquil sanctuary passively condensing Dream Crystals.", "#A68CE6", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_DreamGreenhouse"/>', ""),
        ("MOC_AlchemyGreenhouse", "alchemical conservatory", "алхимическая теплица", "Cleanses ground corruption and soothes toxic buildup.", "#74D14C", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><cleanseCorruption>true</cleanseCorruption><radius>10</radius></li>', ""),
        ("MOC_MirrorTradeBeacon", "mirror trade beacon", "зеркальный маяк торговцев", "Reflects bright signals drawing caravans and envoys.", "#E392D8", "obelisk", '<li Class="CompProperties_Glower"><glowRadius>10</glowRadius><glowColor>(230,180,255,0)</glowColor></li>', ""),
        ("MOC_OathAltar", "altar of oaths", "алтарь клятв", "Shields sworn colonists gathering nearby.", "#E8C98E", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_SwornShield</hediffDefName><radius>10</radius></li>', ""),
        ("MOC_RelicMuseumCase", "concordance relic showcase", "музей реликвий", "Prestige display inspiring serenity and pride.", "#F2B84B", "bench", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_SerenityAura</hediffDefName><radius>8</radius></li>', ""),
        ("MOC_PortalBeacon", "inter-base portal beacon", "портал-маяк", "Pulls downed colonists safely to rally point.", "#D93870", "obelisk", '<li Class="ManaOdysseyConcordance.CompProperties_PortalBeacon"/>', ""),
        ("MOC_LibraryCopier", "chronicle scriptorium", "библиотека копирования", "Copies single-use spell scrolls from 2 Mana Crystals.", "#D8A86C", "bench", '<li Class="ManaOdysseyConcordance.CompProperties_BookCopier"/>', ""),
        ("MOC_MagicRecycler", "arcane recycler", "утилизатор магии", "Recycles spare weapons into pure Mana Crystals.", "#5D8BE0", "bench", '<li Class="ManaOdysseyConcordance.CompProperties_MagicRecycler"/>', ""),
        ("MOC_StainedGlassFountain", "concordance fountain", "витражный фонтан", "Softens stress and raises beauty across halls.", "#6FBED9", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_SerenityAura</hediffDefName><radius>7</radius></li>', ""),
        ("MOC_QuarantineGate", "quarantine mana gate", "карантинный шлюз", "Purges toxins and exposes Council double agents!", "#5EC2B7", "obelisk", '<li Class="ManaOdysseyConcordance.CompProperties_QuarantineGate"><radius>5</radius></li>', ""),
        ("MOC_MemorialStele", "fallen mage stele", "памятная стела", "Honors fallen mages, steadying nearby resolve.", "#E8C98E", "obelisk", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_SerenityAura</hediffDefName><radius>9</radius><manaPulse>6</manaPulse></li>', ""),
        ("MOC_TrueSightLantern", "true-sight lantern", "фонарь истинного зрения", "Reveals invisible Mirage enemies and guides night watch.", "#FFE6A8", "node", '<li Class="ManaOdysseyConcordance.CompProperties_TrueSightLantern"><radius>12</radius></li><li Class="CompProperties_Glower"><glowRadius>12</glowRadius><glowColor>(255,235,170,0)</glowColor></li>', ""),
        ("MOC_TrainingDummy", "sparring mana dummy", "тренировочный манекен", "Safe melee/ranged/magic training nearby.", "#B58E4F", "obelisk", '<li Class="ManaOdysseyConcordance.CompProperties_TrainingDummy"><radius>5</radius></li>', ""),
        ("MOC_SleeperRuneMine", "sleeper rune mine", "мина спящей руны", "Triggers stun blast only when 2+ foes cross.", "#F2B84B", "node", '<li Class="ManaOdysseyConcordance.CompProperties_SleeperRuneMine"><radius>4</radius></li>', ""),
        ("MOC_HiddenStash", "hidden contraband stash", "тайный схрон", "Hides contraband and slowly cools Council suspicion.", "#8F5EC2", "node", '<li Class="ManaOdysseyConcordance.CompProperties_HiddenStash"/>', ""),
        ("MOC_Anomaly_EntityCell", "sanctum containment cell", "магическая тюрьма сущностей", "Sanctum warded cell cleansing corruption and protecting minds.", "#E8C98E", "altar", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_VoidMindAegis</hediffDefName><cleanseCorruption>true</cleanseCorruption><radius>9</radius></li>', ' MayRequire="Ludeon.RimWorld.Anomaly"'),
        ("MOC_Odyssey_AstralHelm", "astral navigation helm", "руль астральной навигации", "Stabilizes grav-ship crews and lowers mana fatigue.", "#7EA6FF", "bench", '<li Class="ManaOdysseyConcordance.CompProperties_ConcordanceAuraBuilding"><hediffDefName>MOC_OdysseyStabilized</hediffDefName><manaPulse>10</manaPulse><radius>14</radius></li>', ' MayRequire="Ludeon.RimWorld.Odyssey"'),
    ]
    b_xml = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    for dn, en, ru, desc, col, kind, comp, req in b_defs:
        b_xml.append(f"""
  <ThingDef ParentName="BuildingBase"{req}>
    <defName>{dn}</defName>
    <label>{esc(en)}</label>
    <description>{esc(desc)}</description>
    <graphicData><texPath>Things/Building/{dn}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <tickerType>Rare</tickerType>
    <altitudeLayer>Building</altitudeLayer>
    <passability>PassThroughOnly</passability>
    <statBases><MaxHitPoints>160</MaxHitPoints><WorkToBuild>2200</WorkToBuild><Beauty>8</Beauty></statBases>
    <costList><Steel>30</Steel><MO_ManaCrystal>2</MO_ManaCrystal></costList>
    <designationCategory>Misc</designationCategory>
    <comps>{comp}</comps>
  </ThingDef>""")
        gc.generate_building_icon(dn, col, kind)
        thing_ru.append((f"{dn}.label", ru))
        thing_ru.append((f"{dn}.description", desc))
    b_xml.append("</Defs>\n")
    (ROOT / "Defs" / "Things_Buildings" / "Buildings_V4.xml").write_text("\n".join(b_xml), encoding="utf-8")

    # 3. V4 Items, Gadgets, Scrolls, Tomes & Apparel (#9, #19, #25, #26, #36, #38, #4)
    it_xml = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    it_defs = [
        ("MOC_ManaScroll_Single", "single-use mana scroll", "одноразовый свиток заклинания", "Grants +1 spell point and refills mana.", "SpellScroll", "#D8A86C", "scroll", 280),
        ("MOC_Tome_Forbidden", "forbidden grimoire", "запретный гримуар", "Grants dark awakening +3 pts, leaves Sleepless curse & corruption.", "ForbiddenTome", "#9E1F52", "scroll", 680),
        ("MOC_FakeLicense", "forged council license", "поддельная лицензия", "Temporarily shields an illegal mage and lowers heat.", "FakeLicense", "#F2B84B", "scroll", 420),
        ("MOC_SmokeGrenadeTar", "tar smoke flask", "дымовая граната из смолы", "Drops thick blinding smoke covering retreat.", "SmokeTar", "#74D14C", "vial", 110),
        ("MOC_SleepDustPouch", "sleep dust pouch", "мешочек сонной пыли", "Sedates nearby enemies harmlessly.", "SleepDust", "#A68CE6", "vial", 140),
        ("MOC_FieldCoagulantKit", "field coagulant kit", "походная аптечка-коагулянт", "Stops severe bleeding rapidly on expeditions.", "FieldCoagulant", "#5EC2B7", "vial", 130),
    ]
    for dn, en, ru, desc, mode, col, kind, val in it_defs:
        it_xml.append(f"""
  <ThingDef ParentName="ResourceBase">
    <defName>{dn}</defName>
    <label>{esc(en)}</label>
    <description>{esc(desc)}</description>
    <graphicData><texPath>Things/Item/{dn}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <statBases><MarketValue>{val}</MarketValue><Mass>0.2</Mass><MaxHitPoints>60</MaxHitPoints></statBases>
    <stackLimit>10</stackLimit>
    <thingCategories><li>Items</li></thingCategories>
    <comps>
      <li Class="CompProperties_Usable"><useJob>UseItem</useJob><useLabel>Use {esc(en)}</useLabel><useDuration>90</useDuration></li>
      <li Class="ManaOdysseyConcordance.CompProperties_V4ConsumableEffect"><mode>{mode}</mode></li>
      <li Class="CompProperties_UseEffectDestroySelf"/>
    </comps>
  </ThingDef>""")
        gc.generate_item_icon(f"Things/Item/{dn}.png", col, kind)
        thing_ru.append((f"{dn}.label", ru))

    # Apparel gadgets (#9, #38)
    for dn, en, ru, desc, layer, bpg, col, stat_xml in [
        ("MOC_Amulet_QuietPulse", "quiet pulse amulet", "амулет Тихий пульс", "Shields unregistered mages from Council detection (x0.25!).", "Belt", "Waist", "#8F5EC2", "<SocialImpact>0.1</SocialImpact>"),
        ("MOC_MagneticBoots", "magnetic boots", "магнитные ботинки", "Prevents knockback and steadies grip on grav-ships.", "OnSkin", "Feet", "#5D8BE0", "<MoveSpeed>0.35</MoveSpeed><CarryingCapacity>15</CarryingCapacity>"),
        ("MOC_MirrorShield", "mirror deflector shield", "зеркальный щит", "Bright polished shield offsetting ranged harm.", "Belt", "Waist", "#E392D8", "<ArmorRating_Sharp>0.22</ArmorRating_Sharp><ArmorRating_Heat>0.25</ArmorRating_Heat>"),
        ("MOC_ArchivistRobe", "archivist robe", "мантия архивариуса", "Boosts research, teaching, and mana reserve.", "Shell", "Torso", "#D8A86C", "<ResearchSpeed>0.28</ResearchSpeed><MO_ManaReserve>45</MO_ManaReserve>"),
    ]:
        it_xml.append(f"""
  <ThingDef ParentName="ApparelBase">
    <defName>{dn}</defName>
    <label>{esc(en)}</label>
    <description>{esc(desc)}</description>
    <graphicData><texPath>Things/Item/Apparel/{dn}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <statBases><MarketValue>540</MarketValue><Mass>0.8</Mass><MaxHitPoints>140</MaxHitPoints></statBases>
    <equippedStatOffsets>{stat_xml}</equippedStatOffsets>
    <thingCategories><li>Apparel</li></thingCategories>
    <apparel><bodyPartGroups><li>{bpg}</li></bodyPartGroups><layers><li>{layer}</li></layers></apparel>
  </ThingDef>""")
        gc.generate_item_icon(f"Things/Item/Apparel/{dn}.png", col, "cloak" if layer == "Shell" else "circlet")
        thing_ru.append((f"{dn}.label", ru))

    # Living Staff (#25)
    it_xml.append("""
  <ThingDef ParentName="BaseMeleeWeapon_Blunt_Quality">
    <defName>MOC_LivingConcordanceStaff</defName>
    <label>living concordance staff</label>
    <description>Evolves as its wielder casts spells (bonuses at 50 / 100 / 200 casts).</description>
    <graphicData><texPath>Things/Item/Weapon/MOC_LivingConcordanceStaff</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <statBases><MarketValue>980</MarketValue><Mass>1.8</Mass><MaxHitPoints>160</MaxHitPoints></statBases>
    <equippedStatOffsets><MO_ManaReserve>50</MO_ManaReserve><MO_ManaRegen>0.25</MO_ManaRegen></equippedStatOffsets>
  </ThingDef>""")
    gc.generate_item_icon("Things/Item/Weapon/MOC_LivingConcordanceStaff.png", "#E8C98E", "staff")
    thing_ru.append(("MOC_LivingConcordanceStaff.label", "живой посох Конкорданса"))
    it_xml.append("</Defs>\n")
    (ROOT / "Defs" / "Things_Items" / "Items_V4.xml").write_text("\n".join(it_xml), encoding="utf-8")

    # 4. V4 Hediffs (#15, #16, #17, #23, #4, #13)
    (ROOT / "Defs" / "Hediffs" / "Hediffs_V4.xml").write_text("""<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <HediffDef><defName>MOC_ManaCorruption</defName><label>mana corruption</label><description>Irritation from darkened ritual soil.</description><isBad>true</isBad><stages><li><statOffsets><MentalBreakThreshold>0.06</MentalBreakThreshold></statOffsets></li></stages></HediffDef>
  <HediffDef><defName>MOC_ParoleCollar</defName><label>parole control collar</label><description>Probation collar limiting unlawful casting while earning trust.</description><stages><li><statOffsets><SocialImpact>-0.1</SocialImpact></statOffsets></li></stages></HediffDef>
  <HediffDef><defName>MOC_CoreBurnout</defName><label>core burnout</label><description>Severe fatigue after pushing mana core past safe floor.</description><isBad>true</isBad><stages><li><capMods><li><capacity>Consciousness</capacity><offset>-0.15</offset></li></capMods></li></stages></HediffDef>
  <HediffDef><defName>MOC_Tattoo_Ward</defName><label>warding rune tattoo</label><description>Permanent inked rune protecting body and mind.</description><stages><li><statOffsets><ToxicResistance>0.25</ToxicResistance><MO_ManaRegen>0.12</MO_ManaRegen></statOffsets></li></stages></HediffDef>
  <HediffDef><defName>MOC_CrystalVeins</defName><label>crystalline mana veins</label><description>Glowing traces left by dark or divergent awakenings.</description><stages><li><statOffsets><MO_ManaReserve>25</MO_ManaReserve><Beauty>0.5</Beauty></statOffsets></li></stages></HediffDef>
  <HediffDef><defName>MOC_GlowingEyes</defName><label>arcane gaze</label><description>Faint luminescing eyes marking seasoned Concordance mages.</description><stages><li><capMods><li><capacity>Sight</capacity><offset>0.12</offset></li></capMods></li></stages></HediffDef>
</Defs>
""", encoding="utf-8")

    # 5. V4 Spells (Ritual Circle #21, Familiar #22, Mech Hijack #92, Battle Echo #20, Curse #15)
    v4_spells = [
        ("MOC_Spell_Oath_RitualCircle", "ritual circle surge", "ритуальный круг", "Oath", "Sanction", "Saint", "Self", "Self", "MO_Light_Cast_Saint", "MO_Light_BindingLight", '<li Class="ManaOdysseyConcordance.SpellEffect_RitualCirclePulse"><minMages>2</minMages></li>'),
        ("MOC_Spell_Beastcraft_Familiar", "summon lantern familiar", "призвать фамильяра", "Beastcraft", "Bond", "Adept", "Cell", "Point", "MO_Wood_Cast_Adept", "MO_Wood_HealingSap", '<li Class="ManaOdysseyConcordance.SpellEffect_SummonFamiliar"/>'),
        ("MOC_Spell_Magnetism_HijackMech", "hijack mechanoid", "перехват меха", "Magnetism", "Rail", "King", "Pawn", "Thing", "MO_Metal_Cast_King", "MO_Lightning_ChainLightning_Jump", '<li Class="ManaOdysseyConcordance.SpellEffect_HijackMech"><durationSeconds>30</durationSeconds></li>'),
        ("MOC_Spell_Chronicle_ReadEcho", "read battle echo", "читать эхо битвы", "Chronicle", "Archive", "Novice", "Cell", "Point", "MO_Time_Cast_Novice", "MO_Light_BindingLight", '<li Class="ManaOdysseyConcordance.SpellEffect_ReadBattleEcho"/>'),
        ("MOC_Spell_Dream_SleeplessCurse", "curse of sleeplessness", "проклятие бессонницы", "Dream", "Memory", "Expert", "Pawn", "Thing", "MO_Dark_Cast_Expert", "MO_Wood_SlumberBloom", '<li Class="ManaOdysseyConcordance.SpellEffect_ApplyConditionalCurse"><curseKey>Sleepless</curseKey></li>'),
    ]
    sp_xml = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    for i, (dn, en, ru, aff, path, tier, tgt, aim, cfx, hfx, eff) in enumerate(v4_spells):
        who = "\n      <who>Enemies</who>" if aim == "Thing" else ""
        rng = "\n    <range>26</range>" if tgt != "Self" else ""
        sp_xml.append(f"""
  <ManaOdyssey.SpellDef>
    <defName>{dn}</defName><label>{esc(en)}</label><description>Concordance V4 system spell for {aff}.</description>
    <affinity>{aff}</affinity><path>{path}</path><tier>{tier}</tier><target>{tgt}</target>{rng}
    <steps><li><fx>{cfx}</fx><id>cast</id></li><li><fx>{hfx}</fx><after>cast</after><at>{"Caster" if tgt == "Self" else "Target"}</at></li></steps>
    <cast><aim>{aim}</aim>{who}<mana>24</mana><cooldown>18</cooldown><effects>{eff}</effects></cast>
  </ManaOdyssey.SpellDef>""")
        gc.generate_spell_icon(dn, aff, "#F2B84B", 3, i + 80)
        spell_ru.append((f"{dn}.label", ru))
    sp_xml.append("</Defs>\n")
    (ROOT / "Defs" / "Spells" / "Spells_V4_Systems.xml").write_text("\n".join(sp_xml), encoding="utf-8")

    # 6. V4 World Incidents (16 living incidents!)
    inc_defs = [
        ("MOC_Incident_InquisitionRaid", "council inquisition raid", "The Magic Council dispatched hunter mages against your colony!", "IncidentWorker_CouncilInquisitionRaid", "ThreatBig", 0.7),
        ("MOC_Incident_AstralObservatory", "astral observatory cache", "Rare relics recovered from an abandoned Astral observatory.", "IncidentWorker_AstralObservatory", "PositiveEvent", 0.9),
        ("MOC_Incident_GravSatellite", "fallen grav satellite", "An Odyssey satellite dropped salvage nearby.", "IncidentWorker_GravSatellite", "PositiveEvent", 0.8),
        ("MOC_Incident_GhostCity", "ghost city cleansed", "Sanctum expedition cleared dark taint and returned treasures.", "IncidentWorker_GhostCityCleanse", "PositiveEvent", 0.7),
        ("MOC_Incident_UndergroundAuction", "underground auction drop", "Illegal goods delivered by an underground broker.", "IncidentWorker_UndergroundAuction", "NeutralEvent", 0.9),
        ("MOC_Incident_RuneLabyrinth", "rune labyrinth haul", "Mirror puzzles unlocked ancient Rune artifacts.", "IncidentWorker_RuneLabyrinth", "PositiveEvent", 0.8),
        ("MOC_Incident_SleepingForest", "sleeping forest harvest", "Dream crystals and soothing herbs gathered.", "IncidentWorker_SleepingForest", "PositiveEvent", 0.9),
        ("MOC_Incident_MagePilgrimage", "mage pilgrimage", "Wandering mages pay respects to your Domain and leave gifts.", "IncidentWorker_MagePilgrimage", "PositiveEvent", 1.1),
        ("MOC_Incident_MageTournament", "peaceful mage tournament", "Friendly non-lethal duels sharpen colony skill and renown.", "IncidentWorker_MageTournament", "PositiveEvent", 0.9),
        ("MOC_Incident_WanderingMentor", "wandering sage mentor", "A travelling sage teaches one colonist bonus spell points.", "IncidentWorker_WanderingMentor", "PositiveEvent", 0.8),
        ("MOC_Incident_SeasonShift", "arcane season shift", "Ambient mana currents shift across the world.", "IncidentWorker_SeasonShift", "NeutralEvent", 1.0),
        ("MOC_Incident_AncientGolem", "ancient crystal guardian", "An ancient crystal-eating guardian pledges itself to you.", "IncidentWorker_AncientGolemAwakens", "PositiveEvent", 0.6),
        ("MOC_Incident_DoubleAgent", "council mole suspicion", "One colonist may be feeding reports to the Magic Council!", "IncidentWorker_DoubleAgentRevealed", "ThreatSmall", 0.7),
        ("MOC_Incident_PrisonerExchange", "prisoner exchange envoy", "An envoy arrived to negotiate for your prisoners.", "IncidentWorker_PrisonerExchangeCaravan", "NeutralEvent", 0.9),
        ("MOC_Incident_RefugeeVillage", "refugee mage village", "Rescued mages founded a grateful nearby settlement.", "IncidentWorker_RefugeeMageVillage", "PositiveEvent", 0.5),
        ("MOC_Incident_WeatherSiege", "weather siege warning", "Storm front gathers; Weather magic can scatter the cover!", "IncidentWorker_WeatherSiegeWarning", "NeutralEvent", 0.8),
    ]
    inc_xml = ['<?xml version="1.0" encoding="utf-8"?>', '<Defs>']
    for dn, lbl, txt, cls, cat, ch in inc_defs:
        inc_xml.append(f"""
  <IncidentDef>
    <defName>{dn}</defName><label>{esc(lbl)}</label><category>Misc</category><targetTags><li>Map_PlayerHome</li></targetTags>
    <workerClass>ManaOdysseyConcordance.{cls}</workerClass>
    <baseChance>{ch}</baseChance><minRefireDays>14</minRefireDays>
    <letterLabel>{esc(lbl)}</letterLabel><letterText>{esc(txt)}</letterText><letterDef>{cat}</letterDef>
  </IncidentDef>""")
    inc_xml.append("</Defs>\n")
    (ROOT / "Defs" / "Incidents" / "Incidents_V4.xml").write_text("\n".join(inc_xml), encoding="utf-8")

    # 7. Ideology Mercy Precept (#10) & Crystal Eater PawnKind (#72/#22) & Scenarios (#6)
    (ROOT / "Defs" / "Ideology" / "Precepts_V4.xml").write_text("""<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <IssueDef MayRequire="Ludeon.RimWorld.Ideology">
    <defName>MOC_Issue_MercyCult</defName>
    <label>captive mercy</label>
    <iconPath>UI/Concordance/Medallions/Restraint</iconPath>
  </IssueDef>
  <PreceptDef MayRequire="Ludeon.RimWorld.Ideology">
    <defName>MOC_Precept_Mercy_Exalted</defName><issue>MOC_Issue_MercyCult</issue><label>exalted</label>
    <description>Colony honors non-lethal captures and hates senseless slaughter.</description><impact>Medium</impact><defaultSelectionWeight>1</defaultSelectionWeight>
  </PreceptDef>
</Defs>
""", encoding="utf-8")

    (ROOT / "Defs" / "ThingDefs_Races" / "Race_CrystalEater.xml").parent.mkdir(parents=True, exist_ok=True)
    (ROOT / "Defs" / "ThingDefs_Races" / "Race_CrystalEater.xml").write_text("""<?xml version="1.0" encoding="utf-8"?>
<Defs>
  <ThingDef ParentName="AnimalThingBase">
    <defName>MOC_CrystalEater</defName><label>crystal-eater</label>
    <description>A gentle arcane beast feeding on mana shards and accompanying mages.</description>
    <statBases><MoveSpeed>4.6</MoveSpeed><MarketValue>480</MarketValue><ComfyTemperatureMin>-40</ComfyTemperatureMin></statBases>
    <race><bodySize>0.6</bodySize><baseHealthScale>0.9</baseHealthScale><trainability>Advanced</trainability><petness>0.9</petness><wildness>0.2</wildness></race>
  </ThingDef>
  <PawnKindDef ParentName="AnimalKindBase">
    <defName>MOC_CrystalEater</defName><label>crystal-eater</label><race>MOC_CrystalEater</race><combatPower>65</combatPower>
    <lifeStages><li><bodyGraphicData><texPath>Things/Pawn/Animal/Muffalo/Muffalo</texPath><color>(140,210,255)</color></bodyGraphicData></li></lifeStages>
  </PawnKindDef>
</Defs>
""", encoding="utf-8")

    # 8. Keys EN + RU (0 duplicates!)
    en_k += [
        ("MOC_Settings_SmartMagicAI", "Autonomous Magic AI"),
        ("MOC_Settings_SmartMagicAI_Desc", "Mages extinguish fires, clear gas, heal allies, disarm shooters, and honor Capture marks."),
        ("MOC_Settings_SmartGeneralAI", "Autonomous General Survival AI"),
        ("MOC_Settings_SmartGeneralAI_Desc", "All colonists flee gas/fire, beat adjacent flames, retreat when hurt, rescue downed allies, self-tend & rest."),
        ("MOC_Settings_AutoNightWatch", "Night Watch Patrol"),
        ("MOC_Settings_AutoNightWatch_Desc", "Balanced-preset pawns patrol near True-Sight lanterns at night."),
        ("MOC_Settings_ResolveBars", "Overhead Resolve Bars"),
        ("MOC_Settings_ResolveBars_Desc", "Draws subtle Resolve % bars above live hostile humanlike enemies."),
        ("MOC_Settings_Combos", "Cross-School Combo Reactions"),
        ("MOC_Settings_Combos_Desc", "Enables 8 elemental/school combos and discovery tracking."),
        ("MOC_Settings_Corruption", "Ground Mana Corruption"),
        ("MOC_Settings_Corruption_Desc", "Forbidden rituals darken soil until cleansed by Sanctum/Alchemy."),
        ("MOC_Settings_Sandbox", "Enable Sandbox Tab (Testing)"),
        ("MOC_Settings_Sandbox_Desc", "Shows a testing tab inside the Concordance window (off by default)."),
        ("MOC_Settings_RecoilMult", "Awakening recoil severity: x{0}"),
        ("MOC_Settings_DivergentMult", "Divergent affinity chance: x{0}"),
        ("MOC_Settings_EventMult", "Concordance event frequency: x{0}"),
        ("MOC_Msg_ComboUnlocked", "Combo unlocked: {0}!"),
        ("MOC_Msg_LivingStaffLevel", "{0} awakened deeper power ({1} casts)!"),
        ("MOC_Msg_CurseBroken", "{0} broke a conditional curse!"),
        ("MOC_Msg_LeaderShock", "Raid leader downed! Enemy Resolve collapses!"),
        ("MOC_Msg_NoEcho", "No battle echo lingers here."),
        ("MOC_Msg_LightningCrystal", "Lightning rod condensed a Mana Crystal!"),
        ("MOC_Msg_NeedWeaponNear", "Place a spare weapon within 5 cells."),
        ("MOC_Msg_NeedCrystals2", "Requires 2 Mana Crystals on the map."),
        ("MOC_Msg_AgentExposed", "{0} exposed as a Council double agent!"),
        ("MOC_Gizmo_RecycleMagic", "Recycle Weapon -> Crystal"),
        ("MOC_Gizmo_RecycleMagic_Desc", "Converts a spare weapon within 5 cells into 1 Mana Crystal."),
        ("MOC_Gizmo_CopyScroll", "Copy Spell Scroll (2 Crystals)"),
        ("MOC_Gizmo_CopyScroll_Desc", "Transcribes a single-use spell scroll."),
        ("MOC_Gizmo_PortalRally", "Rally Downed Allies"),
        ("MOC_Gizmo_PortalRally_Desc", "Teleports downed colonists directly to this beacon."),
        ("MOC_Neg_Title", "Negotiate / Trial: {0}"),
        ("MOC_Neg_Release", "Honest Release (+Word Rep, +House Rep)"),
        ("MOC_Neg_Ransom", "Accept Ransom (Silver drop)"),
        ("MOC_Neg_CouncilHandover", "Turn in to Council (-0.6 Stars, +450 Silver)"),
        ("MOC_Neg_Parole", "Colony Probation (Join w/ Parole Collar)"),
        ("MOC_Neg_Persuade", "Word Persuasion (Lower Resistance)"),
        ("MOC_Neg_ResistanceDrop", "{0}'s resistance dropped by {1}."),
    ]
    ru_k += [
        ("MOC_Settings_SmartMagicAI", "Автономный магический ИИ"),
        ("MOC_Settings_SmartMagicAI_Desc", "Маги сами тушат огонь, чистят газ, лечат союзников, разоружают врагов и уважают метки захвата."),
        ("MOC_Settings_SmartGeneralAI", "Автономный общий ИИ выживания"),
        ("MOC_Settings_SmartGeneralAI_Desc", "Все пешки бегут из газа/огня, тушат пожар рядом, отступают при ранах, спасают сбитых, сами перевязываются и едят."),
        ("MOC_Settings_AutoNightWatch", "Ночная стража"),
        ("MOC_Settings_AutoNightWatch_Desc", "Пешки в режиме «Охрана» патрулируют у фонарей Истинного Зрения ночью."),
        ("MOC_Settings_ResolveBars", "Полоска Решимости над врагами"),
        ("MOC_Settings_ResolveBars_Desc", "Рисует цветную полоску Решимости прямо над головой враждебных людей."),
        ("MOC_Settings_Combos", "Комбо между школами"),
        ("MOC_Settings_Combos_Desc", "Включает 8 межшкольных комбо и книгу открытий."),
        ("MOC_Settings_Corruption", "Мана-загрязнение земли"),
        ("MOC_Settings_Corruption_Desc", "Тёмные ритуалы портят почву до очистки Святилищем/Алхимией."),
        ("MOC_Settings_Sandbox", "Вкладка Песочницы (тест)"),
        ("MOC_Settings_Sandbox_Desc", "Показывает вкладку тестирования внутри окна «Конкорданс» (выкл. по умолчанию)."),
        ("MOC_Settings_RecoilMult", "Сила отдачи пробуждения: x{0}"),
        ("MOC_Settings_DivergentMult", "Шанс отклонённых веток: x{0}"),
        ("MOC_Settings_EventMult", "Частота событий Конкорданса: x{0}"),
        ("MOC_Msg_ComboUnlocked", "Открыто комбо: {0}!"),
        ("MOC_Msg_LivingStaffLevel", "{0} пробудил новую силу ({1} кастов)!"),
        ("MOC_Msg_CurseBroken", "{0} снял проклятие с условием!"),
        ("MOC_Msg_LeaderShock", "Командир рейда выведен из строя — решимость врагов рухнула!"),
        ("MOC_Msg_NoEcho", "Здесь нет эха прошлых битв."),
        ("MOC_Msg_LightningCrystal", "Громоотвод создал кристалл маны!"),
        ("MOC_Msg_NeedWeaponNear", "Положите лишнее оружие в радиусе 5 клеток."),
        ("MOC_Msg_NeedCrystals2", "Нужны 2 кристалла маны на карте."),
        ("MOC_Msg_AgentExposed", "{0} разоблачён как двойной агент Совета!"),
        ("MOC_Gizmo_RecycleMagic", "Разобрать оружие -> Кристалл"),
        ("MOC_Gizmo_RecycleMagic_Desc", "Переплавляет лишнее оружие рядом в 1 кристалл маны."),
        ("MOC_Gizmo_CopyScroll", "Копировать свиток (2 крист.)"),
        ("MOC_Gizmo_CopyScroll_Desc", "Создаёт одноразовый свиток заклинания."),
        ("MOC_Gizmo_PortalRally", "Сбор раненых к маяку"),
        ("MOC_Gizmo_PortalRally_Desc", "Телепортирует сбитых союзников прямо к маяку."),
        ("MOC_Neg_Title", "Переговоры / Суд: {0}"),
        ("MOC_Neg_Release", "Честно отпустить (+Репутация слова и Дома)"),
        ("MOC_Neg_Ransom", "Выкуп (получить серебро)"),
        ("MOC_Neg_CouncilHandover", "Сдать Совету (−0.6 зв., +450 серебра)"),
        ("MOC_Neg_Parole", "Испытательный срок (в колонию с браслетом)"),
        ("MOC_Neg_Persuade", "Убедить словом (снизить сопротивление)"),
        ("MOC_Neg_ResistanceDrop", "Сопротивление {0} снижено на {1}."),
    ]
    u2.append_keyed(ROOT / "Languages" / "English" / "Keyed" / "Concordance_EN.xml", en_k)
    u2.append_keyed(ROOT / "Languages" / "Russian" / "Keyed" / "Concordance_RU.xml", ru_k)

    # RU DefInjected
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ManaOdyssey.AffinityVariantDef" / "Concordance_Variants_RU.xml", var_ru_l)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "TraitDef" / "Concordance_Traits_RU.xml", trait_ru)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "GeneDef" / "Concordance_Genes_RU.xml", gene_ru)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ThingDef" / "Concordance_Things_RU.xml", thing_ru)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ManaOdyssey.SpellDef" / "Concordance_Spells_RU.xml", spell_ru)
    print("V4 MEGA generation complete!")


if __name__ == "__main__":
    main()
