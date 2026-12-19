#!/usr/bin/env python3
"""
Concordance V3 Expansion Generator:
  - 6 new magic schools (Magnetism, Weather, Chronicle, Beastcraft, Astral, Sanctum) -> 16 total!
  - 6 new Mana Domains (MO_Spell_<Key>_ManaDomain)
  - 6 new authored MagicTrees + traits + Biotech genes + crystals + crucible recipes
  - 14 additional 4th-branch specialization spells for existing schools (Restraint/Bastion/Runes/Mirage/Alchemy/Dream/Oath)
  - 2 Royalty items (Crown + Imperial License Scroll)
  - Procedural RGBA PNG artwork for all new medallions, spell icons, crystals, buildings & items
  - Full RU+EN Keyed & RU DefInjected entries (labels + descriptions!)
"""
import sys
import xml.etree.ElementTree as ET
import xml.sax.saxutils as sx
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "scripts"))
import generate_content as gc  # noqa: E402
import upgrade_v2_assets as u2  # noqa: E402

NEW_SCHOOLS = [
    {
        "key": "Magnetism", "kind": "Primary", "color": "#5D8BE0", "weight": 8.2,
        "en_name": "Magnetism", "ru_name": "Магнетизм",
        "en_role": "disarms, rails & mech arcs", "ru_role": "разоружение, рельс и мехи",
        "en_line": "Cobalt poles: rips metal rifles from raiders, launches rail bursts, and repairs friendly mechs.",
        "ru_line": "Кобальтовые полюса: вырывают оружие у врагов, бьют рельсовым импульсом и чинят мехов.",
        "cast_prefix": "MO_Metal_Cast_", "hit_fx": "MO_Lightning_ChainLightning_Jump", "bolt_fx": "MO_Metal_IronSpike_Hit",
        "domain_fx": "MO_Metal_ManaDomain", "domain_form": "MO_Metal_DomainForm",
        "en_domain": "Magnetic Pole", "ru_domain": "Магнитный полюс",
        "paths": ["Attract", "Shield", "Rail"],
        "spells": [
            ("YankArms", "magnetic yank", "Магнитный рывок", "Attract", "Novice", "Cell", "Point", "Anyone", 24,
             "Rips metallic weapons out of hostile hands in a cobalt pulse.", "Вырывает оружие из рук врагов кобальтовым импульсом.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_MagnetDisarmPull"><radius>3.5</radius><disarmOnly>true</disarmOnly></li>', ("Range", 10)),
            ("CoilWard", "induction ward", "Индукционный щит", "Shield", "Novice", "Pawn", "Thing", "Allies", 20,
             "Wraps an ally in magnetic deflection plating.", "Покрывает союзника отражающим магнитным полем.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_SwornShield</hediff><duration>45</duration></li>', ("Ward", 10)),
            ("EmpArc", "rail stun pulse", "Рельсовый импульс", "Rail", "Adept", "Cell", "Point", "Anyone", 26,
             "Disarms foes and blasts nearby mechanoids with EMP shock.", "Разоружает врагов и поражает мехов ЭМИ-ударом.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_MagnetDisarmPull"><radius>4.5</radius><dmg>22</dmg></li>', ("Damage", 12)),
            ("MechPatch", "ferric mend", "Ферромагнитная починка", "Shield", "Adept", "Cell", "Point", "Anyone", 22,
             "Repairs steel turrets, walls, and friendly mechanoids.", "Чинит стальные турели, стены и дружественных мехов.",
             '<li Class="ManaOdyssey.SpellEffect_Repair"><radius>5</radius><amount>220</amount><buildings>true</buildings><mechs>true</mechs></li>', ("Area", 12)),
            ("PolarityPull", "polar vortex", "Полярная воронка", "Attract", "Expert", "Cell", "Point", "Anyone", 26,
             "Yanks enemies inward while stripping their firearms.", "Стягивает врагов в точку, срывая оружие.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_GravityPull"><radius>7</radius><strength>5</strength><stunSeconds>1.5</stunSeconds></li><li Class="ManaOdysseyConcordance.SpellEffect_MagnetDisarmPull"><radius>7</radius><disarmOnly>true</disarmOnly></li>', ("Area", 15)),
            ("RailLance", "railgun lance", "Рельсовое копьё", "Rail", "Saint", "Pawn", "Thing", "Enemies", 30,
             "High-velocity metallic strike piercing heavy armor.", "Сверхскоростной бронебойный рельсовый удар.",
             '<li Class="ManaOdyssey.SpellEffect_Strike"><damage>34</damage><damageDef>Cut</damageDef><armorPenetration>0.9</armorPenetration><stun>1.6</stun></li>', ("Damage", 15)),
            ("StormCage", "faraday cage", "Клетка Фарадея", "Shield", "King", "Cell", "Point", "Anyone", 26,
             "Raises an intercepting dome while disabling hostile gear inside.", "Возводит купол перехвата и отключает вражескую технику внутри.",
             '<li Class="ManaOdyssey.SpellEffect_Dome"><thing>MO_ManaDome</thing><radius>7.5</radius><duration>35</duration></li><li Class="ManaOdysseyConcordance.SpellEffect_MagnetDisarmPull"><radius>8</radius><dmg>28</dmg></li>', ("Duration", 20)),
            ("ApexMagnetar", "magnetar surge", "Всплеск магнетара", "Rail", "God", "Self", "Self", "Anyone", 0,
             "Massive cobalt field: disarms an entire raid, EMP-stuns mechs, and shields colonists.", "Гигантский импульс: разоружает весь рейд, глушит мехов и щитует союзников.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_MagnetDisarmPull"><at>Caster</at><radius>18</radius><dmg>45</dmg></li><li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>70</duration><radius>18</radius></li>', ("Area", 22)),
        ],
    },
    {
        "key": "Weather", "kind": "Secondary", "color": "#6FBED9", "weight": 3.1,
        "en_name": "Weather", "ru_name": "Погода",
        "en_role": "rain, tailwinds & tempests", "ru_role": "дожди, ветра и бури",
        "en_line": "Cerulean skies: extinguishes infernos, sweeps toxic smog, ripens fields, and speeds marching squads.",
        "ru_line": "Лазурные небеса: гасят пожары ливнем, сдувают ядовитый туман, питают посевы и ускоряют отряд.",
        "cast_prefix": "MO_Wind_Cast_", "hit_fx": "MO_Cloud_FogBank", "bolt_fx": "MO_Water_WaterBolt",
        "domain_fx": "MO_Wind_ManaDomain", "domain_form": "MO_Wind_DomainForm",
        "en_domain": "Eye of the Storm", "ru_domain": "Глаз бури",
        "paths": ["Gale", "Harvest", "Stormfront"],
        "spells": [
            ("RainSquall", "local downpour", "Локальный ливень", "Harvest", "Novice", "Cell", "Point", "Anyone", 26,
             "Extinguishes all flames inside a 9-cell downpour.", "Мгновенно тушит все пожары проливным дождём.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_WeatherLocal"><radius>9</radius><action>Extinguish</action></li>', ("Area", 12)),
            ("Tailwind", "favorable tailwind", "Попутный ветер", "Gale", "Novice", "Self", "Self", "Anyone", 0,
             "Speeds marching colonists and caravans nearby.", "Ускоряет движение и устойчивость отряда.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_WeatherLocal"><at>Caster</at><radius>10</radius><action>Tailwind</action></li>', ("Duration", 12)),
            ("ClearSkies", "sweep toxic air", "Сдуть смог", "Gale", "Adept", "Cell", "Point", "Anyone", 24,
             "Clears toxic clouds, smoke, and rot stink across the sector.", "Полностью разгоняет газы, дым и гниль.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_WeatherLocal"><radius>12</radius><action>ClearGas</action></li>', ("Area", 15)),
            ("FertileRain", "monsoon bloom", "Муссонный рост", "Harvest", "Adept", "Cell", "Point", "Anyone", 24,
             "Waters and accelerates crops dramatically.", "Орошает и ускоряет созревание полей.",
             '<li Class="ManaOdyssey.SpellEffect_Grow"><radius>8.5</radius><days>2.2</days></li>', ("Area", 12)),
            ("GaleStun", "squall gust", "Шквальный удар", "Stormfront", "Expert", "Cell", "Point", "Anyone", 26,
             "Stuns hostiles with a blinding thunderstorm front.", "Оглушает врагов внезапным грозовым шквалом.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_WeatherLocal"><radius>8</radius><action>StormStun</action></li>', ("Stun", 15)),
            ("HurricaneWall", "push back gales", "Стена ветров", "Gale", "Saint", "Cell", "Point", "Anyone", 24,
             "Hurls incoming enemies back off defenders.", "Отбрасывает штурмующих врагов мощным ветром.",
             '<li Class="ManaOdyssey.SpellEffect_Knockback"><flyer>MO_SpellShove</flyer><toward>Out</toward><radius>7</radius><distance>6</distance><wallStun>1.5</wallStun></li>', ("Knockback", 18)),
            ("LightningChain", "tempest arc", "Грозовая дуга", "Stormfront", "King", "Pawn", "Thing", "Enemies", 28,
             "Bounces stunning thunder across 6 raiders.", "Оглушает молнией до 6 противников подряд.",
             '<li Class="ManaOdyssey.SpellEffect_Chain"><damage>16</damage><damageDef>Stun</damageDef><jumps>6</jumps><range>7</range><stun>2.5</stun></li>', ("Count", 1)),
            ("SovereignTempest", "sovereign tempest", "Царская буря", "Stormfront", "God", "Self", "Self", "Anyone", 0,
             "Extinguishes all fire, sweeps gas, stuns enemies, and grants tailwind across the battlefield.", "Тушит огонь, чистит воздух, глушит врагов и ускоряет союзников над всем полем.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_WeatherLocal"><at>Caster</at><radius>20</radius><action>Extinguish</action></li><li Class="ManaOdysseyConcordance.SpellEffect_WeatherLocal"><at>Caster</at><radius>20</radius><action>ClearGas</action></li><li Class="ManaOdysseyConcordance.SpellEffect_WeatherLocal"><at>Caster</at><radius>18</radius><action>StormStun</action></li><li Class="ManaOdysseyConcordance.SpellEffect_WeatherLocal"><at>Caster</at><radius>18</radius><action>Tailwind</action></li>', ("Area", 22)),
        ],
    },
    {
        "key": "Chronicle", "kind": "Secondary", "color": "#D8A86C", "weight": 2.9,
        "en_name": "Chronicle", "ru_name": "Летопись",
        "en_role": "training, tactics & heritage", "ru_role": "обучение, тактика и архив",
        "en_line": "Parchment gold: transfers combat insight, speeds learning and crafting, and eases heavy memories.",
        "ru_line": "Золото пергамента: передаёт боевой опыт, ускоряет обучение и ремесло, снимает тяжёлые воспоминания.",
        "cast_prefix": "MO_Time_Cast_", "hit_fx": "MO_Light_BindingLight", "bolt_fx": "MO_Time_SecondHand_Hit",
        "domain_fx": "MO_Time_ManaDomain", "domain_form": "MO_Time_DomainForm",
        "en_domain": "Hall of Memory", "ru_domain": "Зал памяти",
        "paths": ["Archive", "Tactics", "Heritage"],
        "spells": [
            ("StudyPulse", "archivist's spark", "Искра архивариуса", "Archive", "Novice", "Pawn", "Thing", "Allies", 20,
             "Transfers sharp insight granting 1400 XP in the ally's strongest passion and lifting joy.", "Даёт +1400 опыта в любимом навыке и поднимает досуг.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ChronicleStudy"><xpAmount>1400</xpAmount></li>', ("MaxMana", 10)),
            ("ReadFoe", "tactical record", "Тактическая запись", "Tactics", "Novice", "Pawn", "Thing", "Enemies", 28,
             "Logs enemy resolve, weapon status, and faction Word Reputation.", "Фиксирует решимость, оружие и репутацию слова врага.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ReadResolve"/>', ("Range", 12)),
            ("RecallLesson", "master's lesson", "Урок мастера", "Heritage", "Adept", "Pawn", "Thing", "Allies", 20,
             "Grants 2800 XP and calms anxiety for apprentices and young mages.", "Передаёт 2800 опыта и успокаивает учеников.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ChronicleStudy"><xpAmount>2800</xpAmount></li><li Class="ManaOdysseyConcordance.SpellEffect_QuietNight"/>', ("Regen", 12)),
            ("BattleOrder", "chronicle rally", "Боевой указ", "Tactics", "Adept", "Self", "Self", "Anyone", 0,
             "Inspires defenders with tactical unity and calm poise.", "Вдохновляет защитников на точный и спокойный бой.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_BannerUnity</hediff><duration>60</duration><radius>12</radius></li>', ("Area", 12)),
            ("EraseTrauma", "redact trauma", "Стереть травму", "Archive", "Expert", "Pawn", "Thing", "Allies", 20,
             "Redacts one harsh memory cleanly from an ally's mind.", "Стирает одно тяжёлое воспоминание из памяти.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_QuietNight"/>', ("Cooldown", -10)),
            ("GrandSeminar", "academy seminar", "Семинар академии", "Heritage", "Saint", "Self", "Self", "Anyone", 0,
             "Teaches everyone nearby simultaneously with lucid bliss.", "Обучает всех союзников рядом и дарит ясное блаженство.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ChronicleStudy"><xpAmount>3200</xpAmount></li><li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>10</radius><restGain>0.25</restGain><joyGain>0.35</joyGain></li>', ("Area", 15)),
            ("CodexInduction", "codex induction", "Посвящение кодекса", "Heritage", "King", "Pawn", "Thing", "Allies", 14,
             "Legally awakens an apprentice via scholarly Concordance codex.", "Законно пробуждает ученика через кодекс Конкорданса.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ApprenticeAwaken"><bonusPoints>2</bonusPoints><heatReduction>0.25</heatReduction></li>', ("Cost", -15)),
            ("LivingArchive", "living archive", "Живой архив", "Archive", "God", "Self", "Self", "Anyone", 0,
             "Elevates the whole settlement with unity, healing comfort, and refreshed memory.", "Озаряет колонию знаниями, единством и исцелением духа.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ChronicleStudy"><xpAmount>4500</xpAmount></li><li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>20</radius><restGain>0.8</restGain><joyGain>0.8</joyGain></li><li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_BannerUnity</hediff><duration>90</duration><radius>20</radius></li>', ("Area", 22)),
        ],
    },
    {
        "key": "Beastcraft", "kind": "Secondary", "color": "#82B85E", "weight": 3.1,
        "en_name": "Beastcraft", "ru_name": "Звероводство",
        "en_role": "beasts, herds & healing", "ru_role": "звери, стада и забота",
        "en_line": "Moss green bonds: calms manhunters, mends pets, accelerates pastures, and protects herds.",
        "ru_line": "Мшистые узы: усмиряют хищников, лечат питомцев, питают пастбища и берегут стадо.",
        "cast_prefix": "MO_Wood_Cast_", "hit_fx": "MO_Wood_HealingSap", "bolt_fx": "MO_Wood_SeedPod_Burst",
        "domain_fx": "MO_Wood_ManaDomain", "domain_form": "MO_Wood_DomainForm",
        "en_domain": "Call of the Pack", "ru_domain": "Зов стаи",
        "paths": ["Bond", "Pack", "Herd"],
        "spells": [
            ("CalmBeast", "soothe beast", "Успокоить зверя", "Bond", "Novice", "Cell", "Point", "Anyone", 26,
             "Ends manhunter rage and heals nearby tame animals.", "Снимает бешенство зверей и лечит питомцев рядом.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_BeastCalm"><radius>8</radius><healPets>true</healPets></li>', ("Area", 12)),
            ("PastureBloom", "lush pasture", "Пышный луг", "Herd", "Novice", "Cell", "Point", "Anyone", 24,
             "Quickly grows hay, herbs, and grazing grass.", "Мгновенно растит траву, сено и пастбища.",
             '<li Class="ManaOdyssey.SpellEffect_Grow"><radius>7.5</radius><days>2.0</days></li>', ("Area", 12)),
            ("PackHaste", "wolf's pace", "Бег стаи", "Pack", "Adept", "Self", "Self", "Anyone", 0,
             "Speeds bonded fighters and beasts across the field.", "Ускоряет отряд и боевых животных.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_ConvoyPace</hediff><duration>45</duration><radius>10</radius></li>', ("Duration", 12)),
            ("MendHerd", "verdant salve", "Зелёный бальзам", "Herd", "Adept", "Cell", "Point", "Anyone", 22,
             "Tends wounds across pets, herds, and nearby handlers.", "Перевязывает раны питомцам, стаду и погонщикам.",
             '<li Class="ManaOdyssey.SpellEffect_Heal"><radius>6.5</radius><amount>24</amount><tend>true</tend><tendQuality>0.9</tendQuality></li>', ("Healing", 15)),
            ("HerdWard", "iron hide", "Каменная шкура", "Pack", "Expert", "Self", "Self", "Anyone", 0,
             "Protects pets and colonists nearby with natural shields.", "Укрывает питомцев и союзников защитным барьером.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>55</duration><radius>10</radius></li>', ("Ward", 15)),
            ("PurgeStink", "clean barn", "Свежий загон", "Herd", "Saint", "Cell", "Point", "Anyone", 24,
             "Purges rot stink and toxic gas around barns and pens.", "Очищает воздух от гнили и ядов вокруг загонов.",
             '<li Class="ManaOdyssey.SpellEffect_ClearGas"><radius>12</radius></li>', ("Area", 15)),
            ("MassPacifyFauna", "king of the wild", "Царь диких земель", "Bond", "King", "Self", "Self", "Anyone", 0,
             "Calms entire manhunter packs and heals wounded beasts.", "Усмиряет целую стаю хищников и лечит животных.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_BeastCalm"><at>Caster</at><radius>18</radius><healPets>true</healPets></li>', ("Area", 20)),
            ("PrimalSanctuary", "primal sanctuary", "Первозданное убежище", "Bond", "God", "Self", "Self", "Anyone", 0,
             "Harmonizes all fauna, regrows vast fields, and shields the whole settlement.", "Усмиряет зверей, взращивает поля и щитует весь лагерь.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_BeastCalm"><at>Caster</at><radius>24</radius><healPets>true</healPets></li><li Class="ManaOdyssey.SpellEffect_Grow"><at>Caster</at><radius>16</radius><days>3.0</days></li><li Class="ManaOdyssey.SpellEffect_Heal"><at>Caster</at><radius>18</radius><amount>45</amount><tend>true</tend></li>', ("Area", 24)),
        ],
    },
    {
        "key": "Astral", "kind": "Primordial", "color": "#7EA6FF", "weight": 0.27,
        "en_name": "Astral", "ru_name": "Астрал",
        "en_role": "vacuum shields & starlight (Odyssey)", "ru_role": "вакуум-щиты и звёзды (Odyssey)",
        "en_line": "Starlit indigo: shields expeditions from cold/vacuum, blinks across distances, and guides landing zones.",
        "ru_line": "Звёздное индиго: защищает экипаж от холода и вакуума, дарует прыжки и ведёт экспедиции Odyssey.",
        "cast_prefix": "MO_Star_Cast_", "hit_fx": "MO_Star_Stardust_Hit", "bolt_fx": "MO_Star_Stardust_Hit",
        "domain_fx": "MO_Star_ManaDomain", "domain_form": "MO_Star_DomainForm",
        "en_domain": "Starlit Sea", "ru_domain": "Звёздное море",
        "paths": ["Orbit", "Vacuum", "Beacon"],
        "spells": [
            ("StarStep", "astral blink", "Астральный шаг", "Orbit", "Novice", "Cell", "Point", "Anyone", 26,
             "Crisp blink teleport to clear ground.", "Чёткий звёздный скачок в безопасную клетку.",
             '<li Class="ManaOdyssey.SpellEffect_Leap"><flyer>MO_SpellShove</flyer></li>', ("Range", 12)),
            ("StarlightGlow", "astral lantern", "Астральный фонарь", "Beacon", "Novice", "Self", "Self", "Anyone", 0,
             "Refreshes crew resolve, mood, and mana stamina.", "Восстанавливает бодрость и ясность экипажа.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>8</radius><restGain>0.25</restGain><joyGain>0.25</joyGain></li>', ("MaxMana", 12)),
            ("VoidShell", "vacuum shell", "Вакуум-оболочка", "Vacuum", "Adept", "Self", "Self", "Anyone", 0,
             "Shields nearby colonists with armored protection against harsh frontiers.", "Укрывает отряд защитными щитами в суровых условиях.",
             '<li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>60</duration><radius>8</radius></li>', ("Ward", 15)),
            ("StarGather", "orbital retrieve", "Орбитальный сбор", "Beacon", "Expert", "Cell", "Point", "Anyone", 28,
             "Teleports loose salvage and downed allies safely to the caster.", "Телепортирует припасы и раненых союзников прямо к магу.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_PocketGather"><radius>11</radius><gatherItems>true</gatherItems><gatherDownedAllies>true</gatherDownedAllies></li>', ("Range", 15)),
            ("MeteorFlare", "astral lance", "Астральное копьё", "Orbit", "Saint", "Pawn", "Thing", "Enemies", 32,
             "Calls down a piercing star-lance through heavy armor.", "Обрушивает бронебойный луч звезды сквозь любую броню.",
             '<li Class="ManaOdyssey.SpellEffect_Strike"><damage>38</damage><damageDef>Burn</damageDef><armorPenetration>0.85</armorPenetration><stun>1.8</stun></li>', ("Damage", 18)),
            ("StarGate", "starlight gate", "Звёздные врата", "Beacon", "King", "Cell", "Point", "Anyone", 30,
             "Opens a two-way stellar gate for rapid troop deployment.", "Открывает двусторонний звёздный портал.",
             '<li Class="ManaOdyssey.SpellEffect_Gate"><thing>MO_ManaGate</thing><duration>60</duration></li>', ("Duration", 20)),
            ("OrbitCollapse", "zenith ward", "Купол зенита", "Vacuum", "Emperor", "Cell", "Point", "Anyone", 26,
             "Projects a wide intercepting astral dome shielding an entire landing camp.", "Накрывает лагерь непроницаемым звёздным куполом.",
             '<li Class="ManaOdyssey.SpellEffect_Dome"><thing>MO_ManaDome</thing><radius>10</radius><duration>45</duration></li>', ("Area", 18)),
            ("CelestialOdyssey", "celestial odyssey", "Небесная одиссея", "Orbit", "God", "Self", "Self", "Anyone", 0,
             "Full expedition miracle: protects, heals, refreshes, and nullifies hostile fire across 20 cells.", "Высшее чудо экспедиции: щиты, лечение, бодрость и отмена вражеских снарядов.",
             '<li Class="ManaOdyssey.SpellEffect_Nullify"><at>Caster</at><radius>20</radius><flights>true</flights><curses>true</curses></li><li Class="ManaOdyssey.SpellEffect_Hediff"><at>Caster</at><hediff>MOC_SwornShield</hediff><duration>90</duration><radius>20</radius></li><li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>20</radius><restGain>0.75</restGain><joyGain>0.75</joyGain></li>', ("Area", 24)),
        ],
    },
    {
        "key": "Sanctum", "kind": "Primordial", "color": "#E8C98E", "weight": 0.25,
        "en_name": "Sanctum", "ru_name": "Святилище",
        "en_role": "consecration & anti-anomaly wards", "ru_role": "освящение и защита от скверны",
        "en_line": "Gilded temples: cleanses filth, calms dread, shields minds from Anomaly horrors, and upholds peace.",
        "ru_line": "Позолоченные храмы: очищают скверну, успокаивают ужас, берегут разум от Anomaly и хранят мир.",
        "cast_prefix": "MO_Light_Cast_", "hit_fx": "MO_Light_BindingLight", "bolt_fx": "MO_Light_RadiantLance_Hit",
        "domain_fx": "MO_Light_ManaDomain", "domain_form": "MO_Light_DomainForm",
        "en_domain": "Hallowed Temple", "ru_domain": "Неприкосновенный храм",
        "paths": ["Wards", "Containment", "Consecrate"],
        "spells": [
            ("ConsecrateFloor", "consecrate hall", "Освящение зала", "Consecrate", "Novice", "Cell", "Point", "Anyone", 22,
             "Cleanses filth and wraps nearby colonists in calm serenity.", "Смывает скверну и дарует колонистам безмятежность.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SanctumConsecrate"><radius>8</radius></li>', ("Area", 12)),
            ("MindWard", "ward against dread", "Оберег от ужаса", "Containment", "Novice", "Pawn", "Thing", "Allies", 20,
             "Steadies nerve and sharpens perception against dark entities.", "Укрепляет рассудок и зрение против тёмных сущностей.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SanctumConsecrate"><radius>3</radius></li>', ("Duration", 15)),
            ("PurgeCurses", "purify evil", "Изгнание проклятий", "Wards", "Adept", "Cell", "Point", "Anyone", 24,
             "Strips curses, dark buffs, and incoming projectiles in golden light.", "Снимает проклятия, усиления врага и снаряды.",
             '<li Class="ManaOdyssey.SpellEffect_Nullify"><radius>7</radius><curses>true</curses><buffs>true</buffs><flights>true</flights></li>', ("Area", 12)),
            ("SanctuaryMend", "temple restoration", "Храмовое исцеление", "Consecrate", "Adept", "Cell", "Point", "Anyone", 22,
             "Tends wounds cleanly and curbs blood loss.", "Мягко залечивает раны и останавливает кровь.",
             '<li Class="ManaOdyssey.SpellEffect_Heal"><radius>6</radius><amount>24</amount><tend>true</tend><tendQuality>1.0</tendQuality><bloodLoss>0.35</bloodLoss></li>', ("Healing", 15)),
            ("HallowPacify", "temple truce", "Храмовое перемирие", "Containment", "Expert", "Cell", "Point", "Anyone", 24,
             "Pacifies raging minds and gently sedates aggressive intruders.", "Усмиряет ярость и мягко усыпляет вторгшихся.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_MassPacify"><radius>8.5</radius><hostileSedate>0.55</hostileSedate></li>', ("Area", 15)),
            ("WardDome", "hallowed dome", "Священный купол", "Wards", "Saint", "Cell", "Point", "Anyone", 24,
             "Erects a protective light dome cleansing everyone inside.", "Возводит священный купол и очищает всех внутри.",
             '<li Class="ManaOdyssey.SpellEffect_Dome"><thing>MO_ManaDome</thing><radius>8</radius><duration>40</duration></li><li Class="ManaOdysseyConcordance.SpellEffect_SanctumConsecrate"><radius>8</radius></li>', ("Duration", 20)),
            ("BlessedCharter", "blessed induction", "Благословенное посвящение", "Consecrate", "King", "Pawn", "Thing", "Allies", 16,
             "Lawfully awakens a faithful colonist with reduced Council scrutiny.", "Законно пробуждает достойного колониста без гнева Совета.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_ApprenticeAwaken"><bonusPoints>3</bonusPoints><heatReduction>0.40</heatReduction></li>', ("Cost", -15)),
            ("GrandBasilica", "grand basilica", "Великая базилика", "Wards", "God", "Self", "Self", "Anyone", 0,
             "Consecrates the entire colony: wipes filth, heals wounds, pacifies raiders, and shields every mind.", "Освящает колонию: убирает скверну, исцеляет, усмиряет врагов и защищает разум.",
             '<li Class="ManaOdysseyConcordance.SpellEffect_SanctumConsecrate"><at>Caster</at><radius>22</radius></li><li Class="ManaOdysseyConcordance.SpellEffect_MassPacify"><at>Caster</at><radius>20</radius><hostileSedate>0.85</hostileSedate></li><li Class="ManaOdyssey.SpellEffect_Heal"><at>Caster</at><radius>20</radius><amount>50</amount><tend>true</tend></li>', ("Area", 24)),
        ],
    },
]

EXTRA_BRANCH_SPELLS = [
    # 4th-branch specialization spells for existing schools!
    ("Restraint", "Negotiation", "Adept", "ParoleEcho", "diplomatic reprieve", "Дипломатическая отсрочка",
     '<li Class="ManaOdysseyConcordance.SpellEffect_OfferSurrender"><radius>6</radius><threshold>52</threshold><offerSeconds>55</offerSeconds><allowHealthy>true</allowHealthy></li>', "MO_Water_Cast_Adept", "MO_Mana_Bind", "Cell", "Point"),
    ("Restraint", "Negotiation", "Saint", "SafeCorridor", "corridor of peace", "Коридор мира",
     '<li Class="ManaOdysseyConcordance.SpellEffect_MassPacify"><radius>10</radius><hostileSedate>0.45</hostileSedate></li><li Class="ManaOdysseyConcordance.SpellEffect_SafeExitOffer"/>', "MO_Water_Cast_Saint", "MO_Light_BindingLight", "Cell", "Point"),
    ("Bastion", "Siege", "Expert", "BreachWall", "breach breaker", "Лом баррикад",
     '<li Class="ManaOdysseyConcordance.SpellEffect_AcidPaste"><radius>3</radius><dmgFactor>0.75</dmgFactor></li>', "MO_Earth_Cast_Expert", "MO_Earth_StoneWall", "Cell", "Point"),
    ("Bastion", "Siege", "Saint", "RepairLine", "siege restoration", "Восстановление линии",
     '<li Class="ManaOdyssey.SpellEffect_Repair"><radius>8</radius><amount>350</amount><buildings>true</buildings><mechs>true</mechs></li>', "MO_Earth_Cast_Saint", "MO_Earth_StoneWall", "Cell", "Point"),
    ("Runes", "Relays", "Expert", "FeedNode", "relay conduit node", "Узел подпитки контура",
     '<li Class="ManaOdysseyConcordance.SpellEffect_PlaceContourNode"><nodeKind>Feed</nodeKind><filterMode>Allies</filterMode><maxNodes>5</maxNodes><durationSeconds>240</durationSeconds></li>', "MO_Light_Cast_Expert", "MO_Mana_Seal", "Cell", "Point"),
    ("Runes", "Relays", "Saint", "HealNode", "relay mending node", "Узел исцеления контура",
     '<li Class="ManaOdysseyConcordance.SpellEffect_PlaceContourNode"><nodeKind>Heal</nodeKind><filterMode>Allies</filterMode><maxNodes>5</maxNodes><durationSeconds>240</durationSeconds></li>', "MO_Light_Cast_Saint", "MO_Mana_Seal", "Cell", "Point"),
    ("Mirage", "Optics", "Expert", "SolarMirror", "solar daylight facet", "Солнечная грань",
     '<li Class="ManaOdysseyConcordance.SpellEffect_PlaceMirrorFacet"><mode>Solar</mode></li>', "MO_Cloud_Cast_Expert", "MO_Cloud_FogBank", "Cell", "Point"),
    ("Mirage", "Optics", "Saint", "PeriscopeFacet", "periscope vantage", "Перископическая грань",
     '<li Class="ManaOdysseyConcordance.SpellEffect_PlaceMirrorFacet"><mode>Periscope</mode></li>', "MO_Cloud_Cast_Saint", "MO_Cloud_FogBank", "Cell", "Point"),
    ("Alchemy", "Distillation", "Expert", "NeutralizeField", "neutralize reaction", "Нейтрализатор реакции",
     '<li Class="ManaOdysseyConcordance.SpellEffect_TarTransform"><radius>8</radius><mode>Clear</mode></li><li Class="ManaOdyssey.SpellEffect_ClearGas"><radius>10</radius></li>', "MO_Wood_Cast_Expert", "MO_Wood_HealingSap", "Cell", "Point"),
    ("Alchemy", "Distillation", "Saint", "MassCoagulate", "field coagulant mist", "Полевой коагулянт",
     '<li Class="ManaOdyssey.SpellEffect_Hediff"><hediff>MOC_Coagulant</hediff><duration>90</duration><radius>7</radius></li>', "MO_Wood_Cast_Saint", "MO_Wood_HealingSap", "Cell", "Point"),
    ("Dream", "Memory", "Expert", "CalmSleepers", "lullaby of peace", "Сон без тревог",
     '<li Class="ManaOdysseyConcordance.SpellEffect_LucidRefresh"><at>Caster</at><radius>12</radius><restGain>0.40</restGain><joyGain>0.35</joyGain></li>', "MO_Dark_Cast_Expert", "MO_Wood_SlumberBloom", "Self", "Self"),
    ("Dream", "Memory", "Saint", "MassNightmare", "wave of dread", "Волна кошмара",
     '<li Class="ManaOdysseyConcordance.SpellEffect_NightmareStrike"><drainRest>0.22</drainRest><threshold>0.75</threshold><durationSeconds>28</durationSeconds></li>', "MO_Dark_Cast_Saint", "MO_Wood_SlumberBloom", "Pawn", "Thing"),
    ("Oath", "Sanction", "Expert", "StayByMe", "oath: shoulder to shoulder", "обет: плечом к плечу",
     '<li Class="ManaOdysseyConcordance.SpellEffect_ConditionalOath"><oathKind>StayByCaster</oathKind><checkRadius>4.5</checkRadius><durationSeconds>40</durationSeconds></li>', "MO_Light_Cast_Expert", "MO_Light_BindingLight", "Pawn", "Thing"),
    ("Oath", "Sanction", "Saint", "AuditPact", "oath: audit resolve", "обет: проверка долга",
     '<li Class="ManaOdysseyConcordance.SpellEffect_ReadResolve"/>', "MO_Light_Cast_Saint", "MO_Light_BindingLight", "Pawn", "Thing"),
]


def esc(s):
    return sx.escape(str(s), {'"': "&quot;"})


def append_defs_xml(path: Path, inner: str):
    if not path.exists():
        path.write_text('<?xml version="1.0" encoding="utf-8"?>\n<Defs>\n' + inner + '\n</Defs>\n', encoding="utf-8")
        return
    txt = path.read_text(encoding="utf-8")
    txt = txt.replace("</Defs>", inner + "\n</Defs>")
    path.write_text(txt, encoding="utf-8")


def main():
    spell_ru = []
    thing_ru = []
    trait_ru = []
    gene_ru = []

    # 1. Build the 6 new schools completely
    domain_blocks = []
    for sc in NEW_SCHOOLS:
        # Wrap trailing passive tuple as list [(stat, val)] expected by generate_content.py
        sc["spells"] = [tuple(list(sp[:-1]) + [[sp[-1]]]) if isinstance(sp[-1], tuple) else sp for sp in sc["spells"]]
        key = sc["key"]
        spell_ru.extend(gc.build_spell_xml(sc))
        gc.build_tree_xml(sc)
        gc.generate_medallion(key, sc["color"])
        gc.generate_crystal_icon(key, sc["color"])

        # Add Mana Domain XML
        dom_dn = f"MO_Spell_{key}_ManaDomain"
        domain_blocks.append(f"""
  <ManaOdyssey.SpellDef>
    <defName>{dom_dn}</defName>
    <label>Mana Domain: {esc(sc["en_domain"])}</label>
    <description>The pinnacle of {esc(sc["en_name"])} magic: spreads {esc(sc["en_domain"])} around the mage, removing line-of-sight limits and accelerating school spells threefold.</description>
    <affinity>{key}</affinity>
    <path>Domain</path>
    <tier>God</tier>
    <target>Self</target>
    <steps>
      <li><fx>{sc["cast_prefix"]}God</fx><id>cast</id></li>
      <li><fx>{sc["domain_fx"]}</fx><id>domain</id><after>cast</after><scale>0.875</scale><hold>8</hold></li>
      <li><fx>{sc["domain_form"]}</fx><id>form</id><after>cast</after><hold>8</hold></li>
    </steps>
    <cast>
      <aim>Self</aim><castTime>3</castTime><cooldown>1000</cooldown><noWaiver>true</noWaiver>
      <effects><li Class="ManaOdyssey.SpellEffect_ManaDomain"><at>Caster</at><step>domain</step><formStep>form</formStep><radius>14</radius><duration>30</duration></li></effects>
    </cast>
    <levels>
      <li><stat>Area</stat><value>20</value></li><li><stat>Duration</stat><value>50</value></li>
      <li><stat>Area</stat><value>20</value></li><li><stat>Area</stat><value>30</value></li>
    </levels>
  </ManaOdyssey.SpellDef>""")
        gc.generate_spell_icon(dom_dn, key, sc["color"], 6, 99)
        spell_ru.append(f"  <{dom_dn}.label>Домен Маны: {esc(sc['ru_domain'])}</{dom_dn}.label>")

        # Trait, Biotech Gene, Crystal + Crucible recipe
        append_defs_xml(ROOT / "Defs" / "Traits" / "Traits_Concordance.xml", f"""
  <TraitDef>
    <defName>MO_Mage_{key}</defName>
    <degreeDatas><li><label>{esc(sc['en_name'].lower())} mage</label><description>Attuned naturally to {esc(sc['en_name'])} magic ({esc(sc['en_role'])}).</description></li></degreeDatas>
  </TraitDef>""")
        trait_ru.append((f"MO_Mage_{key}.degreeDatas.0.label", f"маг ({sc['ru_name'].lower()})"))

        append_defs_xml(ROOT / "Defs" / "Genes" / "Genes_Concordance.xml", f"""
  <GeneDef MayRequire="Ludeon.RimWorld.Biotech">
    <defName>MO_Gene_{key}</defName>
    <label>{esc(sc['en_name'].lower())} affinity</label>
    <description>Carries innate {esc(sc['en_name'])} affinity.</description>
    <iconPath>UI/Concordance/Medallions/{key}</iconPath>
    <biostatCpx>1</biostatCpx><biostatMet>-1</biostatMet>
  </GeneDef>""")
        gene_ru.append((f"MO_Gene_{key}.label", f"стихия: {sc['ru_name'].lower()}"))

        append_defs_xml(ROOT / "Defs" / "Things_Items" / "Items_Crystals.xml", f"""
  <ThingDef ParentName="MO_ManaCrystalBase">
    <defName>MO_ManaCrystal_{key}</defName>
    <label>{esc(sc['en_name'].lower())} mana crystal</label>
    <description>Attuned to {esc(sc['en_name'])} magic.</description>
    <graphicData><texPath>Things/Item/Crystals/MO_ManaCrystal_{key}</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <tradeTags><li>MO_ManaCrystal</li><li>MO_AffinityCrystal</li></tradeTags>
  </ThingDef>
  <RecipeDef>
    <defName>MO_Attune_{key}</defName>
    <label>attune {esc(sc['en_name'].lower())} crystal</label>
    <description>Attune raw mana crystals to {esc(sc['en_name'])}.</description>
    <jobString>Attuning {esc(sc['en_name'].lower())} crystal.</jobString>
    <workAmount>1200</workAmount>
    <recipeUsers><li>MO_ManaCrucible</li></recipeUsers>
    <ingredients><li><filter><thingDefs><li>MO_ManaCrystal</li></thingDefs></filter><count>1</count></li></ingredients>
    <products><MO_ManaCrystal_{key}>1</MO_ManaCrystal_{key}></products>
    <modExtensions><li Class="ManaOdyssey.Crafting.AttuneExtension"><affinity>{key}</affinity></li></modExtensions>
  </RecipeDef>""")
        thing_ru.append((f"MO_ManaCrystal_{key}.label", f"кристалл ({sc['ru_name'].lower()})"))

    append_defs_xml(ROOT / "Defs" / "Spells" / "Spells_Domains.xml", "\n".join(domain_blocks))

    # 2. Add 14 extra 4th-branch specialization spells!
    extra_xml = []
    for idx, (aff, path, tier, sname, en_lbl, ru_lbl, eff, cast_fx, hit_fx, target, aim) in enumerate(EXTRA_BRANCH_SPELLS):
        dn = f"MOC_Spell_{aff}_{sname}"
        rng = "\n    <range>26</range>" if target != "Self" else ""
        who = "\n      <who>Allies</who>" if aim == "Thing" else ""
        if aff == "Dream" and sname == "MassNightmare":
            who = "\n      <who>Enemies</who>"
        extra_xml.append(f"""
  <ManaOdyssey.SpellDef>
    <defName>{dn}</defName>
    <label>{esc(en_lbl)}</label>
    <description>Concordance specialization ({esc(path)}) spell for {esc(aff)}.</description>
    <affinity>{aff}</affinity><path>{path}</path><tier>{tier}</tier><target>{target}</target>{rng}
    <steps><li><fx>{cast_fx}</fx><id>cast</id></li><li><fx>{hit_fx}</fx><after>cast</after><at>{"Caster" if target == "Self" else "Target"}</at></li></steps>
    <cast><aim>{aim}</aim>{who}<mana>{gc.TIER_COSTS[tier]}</mana><cooldown>{gc.TIER_CDS[tier]}</cooldown><effects>{eff}</effects></cast>
  </ManaOdyssey.SpellDef>""")
        sc_col = next((s["color"] for s in gc.SCHOOLS if s["key"] == aff), "#FFFFFF")
        gc.generate_spell_icon(dn, aff, sc_col, gc.TIERS.index(tier), idx + 50)
        spell_ru.append(f"  <{dn}.label>{esc(ru_lbl)}</{dn}.label>")

        # Attach neatly to school's MagicTree (outer lane +780 to never overlap!)
        tp = ROOT / "Defs" / "MagicTrees" / f"MagicTree_{aff}.xml"
        ttxt = tp.read_text(encoding="utf-8")
        if dn not in ttxt:
            y_pos = -1520 if tier == "Expert" else (-2120 if tier == "Saint" else -960)
            nid = "b4_" + sname.lower()
            x_pos = -760 if (idx % 2 == 0) else 760
            ttxt = ttxt.replace("    </nodes>", f'      <li><id>{nid}</id><spell>{dn}</spell><pos>{x_pos},{y_pos}</pos></li>\n    </nodes>')
            ttxt = ttxt.replace("    </links>", f'      <li>core {nid}</li>\n    </links>')
            tp.write_text(ttxt, encoding="utf-8")

    append_defs_xml(ROOT / "Defs" / "Spells" / "Spells_V3_Branches.xml", "\n".join(extra_xml))

    # 3. Royalty items (Crown + Imperial License Scroll)
    append_defs_xml(ROOT / "Defs" / "Things_Items" / "Items_DLC.xml", """
  <ThingDef ParentName="ApparelBase" MayRequire="Ludeon.RimWorld.Royalty">
    <defName>MOC_RoyalManaCrown</defName>
    <label>concordance royal crown</label>
    <description>A gilded crown fitted with Astral and Sanctum prisms. Elevates psyfocus gain, mana reserve, diplomacy, and authority.</description>
    <graphicData><texPath>Things/Item/Apparel/MOC_RoyalManaCrown</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <costList><Gold>25</Gold><Plasteel>10</Plasteel><MO_ManaCrystal>6</MO_ManaCrystal></costList>
    <recipeMaker><researchPrerequisite>MOC_Royalty_Scepter</researchPrerequisite><recipeUsers><li>MOC_SealWorkbench</li></recipeUsers><unfinishedThingDef>UnfinishedApparel</unfinishedThingDef></recipeMaker>
    <statBases><MarketValue>1450</MarketValue><WorkToMake>14000</WorkToMake><Mass>0.5</Mass><MaxHitPoints>150</MaxHitPoints></statBases>
    <equippedStatOffsets><MeditationFocusGain>0.30</MeditationFocusGain><MO_ManaReserve>65</MO_ManaReserve><SocialImpact>0.25</SocialImpact><NegotiationAbility>0.20</NegotiationAbility></equippedStatOffsets>
    <thingCategories><li>Apparel</li></thingCategories>
    <apparel><bodyPartGroups><li>UpperHead</li></bodyPartGroups><layers><li>Overhead</li></layers></apparel>
  </ThingDef>

  <ThingDef ParentName="ResourceBase" MayRequire="Ludeon.RimWorld.Royalty">
    <defName>MOC_ImperialLicenseScroll</defName>
    <label>imperial mana pardon scroll</label>
    <description>An official Imperial pardon clearing 1.2 stars of Magic Council notoriety and topping up mana reserves.</description>
    <graphicData><texPath>Things/Item/MOC_ImperialLicenseScroll</texPath><graphicClass>Graphic_Single</graphicClass></graphicData>
    <statBases><MarketValue>520</MarketValue><Mass>0.2</Mass><MaxHitPoints>60</MaxHitPoints></statBases>
    <stackLimit>10</stackLimit>
    <thingCategories><li>Items</li></thingCategories>
    <costList><Gold>10</Gold><MO_ManaCrystal>4</MO_ManaCrystal></costList>
    <recipeMaker><researchPrerequisite>MOC_Royalty_PsyConcordance</researchPrerequisite><recipeUsers><li>MOC_AcademicLectern</li></recipeUsers></recipeMaker>
    <comps>
      <li Class="CompProperties_Usable"><useJob>UseItem</useJob><useLabel>Present imperial pardon</useLabel><useDuration>90</useDuration></li>
      <li Class="ManaOdysseyConcordance.CompProperties_ManaFlask"><heatReduction>1.2</heatReduction><manaRestore>100</manaRestore><restRestore>0.15</restRestore></li>
      <li Class="CompProperties_UseEffectDestroySelf"/>
    </comps>
  </ThingDef>""")

    # 4. PNGs for V3 buildings & Royalty items
    for name, col, kind in [
        ("MOC_DraftingTable", "#F2B84B", "bench"),
        ("MOC_OpticsBench", "#E392D8", "bench"),
        ("MOC_ReactionTable", "#74D14C", "bench"),
        ("MOC_FumeHood", "#74D14C", "battery"),
        ("MOC_GuardPost", "#5EC2B7", "obelisk"),
        ("MOC_Odyssey_VacuumDome", "#7EA6FF", "altar"),
        ("MOC_Odyssey_RiftSurveyor", "#D93870", "battery"),
    ]:
        gc.generate_building_icon(name, col, kind)
    gc.generate_item_icon("Things/Item/Apparel/MOC_RoyalManaCrown.png", "#F5D98E", "circlet")
    gc.generate_item_icon("Things/Item/MOC_ImperialLicenseScroll.png", "#E8D58E", "scroll")

    # 5. Update EN + RU Keyed strings (6 schools + UI tab + inspect + gizmos + council)
    en_keys = [
        ("MOC_Tab_Title", "MANA ODYSSEY: Concordance Registry"),
        ("MOC_Tab_Summary", "Active contour nodes: {0}  |  Mirror facets: {1}  |  Council notoriety: {2} stars"),
        ("MOC_Tab_MagesHeader", "Colony Mages"),
        ("MOC_Tab_FactionsHeader", "Faction Word Reputation (Surrender Trust)"),
        ("MOC_Tab_Licensed", "Licensed"),
        ("MOC_Tab_Illegal", "Unregistered / Illegal"),
        ("MOC_Tab_Unregistered", "Awakened"),
        ("MOC_Tab_Recoil", "RECOIL"),
        ("MOC_Tab_Debt", "ABYSS DEBT"),
        ("MOC_Tab_Oath", "ACTIVE OATH"),
        ("MOC_Tab_Jump", "Select"),
        ("MOC_Inspect_Resolve", "Resolve: {0}%"),
        ("MOC_Council_AcademyGift", "Academy envoy commendation"),
        ("MOC_Gizmo_RecycleAmpoules", "Recycle 3 Ampoules -> Crystal"),
        ("MOC_Gizmo_RecycleAmpoules_Desc", "Purifies 3 Empty Ampoules into 1 pure Mana Crystal."),
    ]
    ru_keys = [
        ("MOC_Tab_Title", "MANA ODYSSEY: Реестр Конкорданса"),
        ("MOC_Tab_Summary", "Активные узлы рун: {0}  |  Грани зеркал: {1}  |  Розыск Совета: {2} зв."),
        ("MOC_Tab_MagesHeader", "Маги колонии"),
        ("MOC_Tab_FactionsHeader", "Репутация слова у фракций (доверие при сдаче)"),
        ("MOC_Tab_Licensed", "Лицензирован"),
        ("MOC_Tab_Illegal", "Нелегальный"),
        ("MOC_Tab_Unregistered", "Пробуждён"),
        ("MOC_Tab_Recoil", "ОТДАЧА"),
        ("MOC_Tab_Debt", "ДОЛГ БЕЗДНЫ"),
        ("MOC_Tab_Oath", "ОБЕТ"),
        ("MOC_Tab_Jump", "Выбрать"),
        ("MOC_Inspect_Resolve", "Решимость: {0}%"),
        ("MOC_Council_AcademyGift", "Поощрение делегации Академии"),
        ("MOC_Gizmo_RecycleAmpoules", "Переработать 3 ампулы -> Кристалл"),
        ("MOC_Gizmo_RecycleAmpoules_Desc", "Очищает 3 пустые ампулы в 1 чистый кристалл маны."),
    ]
    for sc in NEW_SCHOOLS:
        k = sc["key"]
        en_keys += [(f"MO_Affinity_{k}", sc["en_name"]), (f"MO_Grimoire_Role_{k}", sc["en_role"]), (f"MO_Grimoire_Line_{k}", sc["en_line"])]
        ru_keys += [(f"MO_Affinity_{k}", sc["ru_name"]), (f"MO_Grimoire_Role_{k}", sc["ru_role"]), (f"MO_Grimoire_Line_{k}", sc["ru_line"])]

    u2.append_keyed(ROOT / "Languages" / "English" / "Keyed" / "Concordance_EN.xml", en_keys)
    u2.append_keyed(ROOT / "Languages" / "Russian" / "Keyed" / "Concordance_RU.xml", ru_keys)

    # 6. RU DefInjected updates
    sp_pairs = []
    for line in spell_ru:
        tag = line.strip().split(">", 1)[0][1:]
        val = line.strip().split(">", 1)[1].rsplit("<", 1)[0]
        sp_pairs.append((tag, val))
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ManaOdyssey.SpellDef" / "Concordance_Spells_RU.xml", sp_pairs)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "TraitDef" / "Concordance_Traits_RU.xml", trait_ru)
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "GeneDef" / "Concordance_Genes_RU.xml", gene_ru + [
        ("MOC_Gene_RecoilResistant.label", "стойкость к отдаче"),
        ("MOC_Gene_QuietAura.label", "тихая аура"),
        ("MOC_Gene_MercifulSoul.label", "милосердная душа"),
        ("MOC_Gene_LucidSleeper.label", "ясный сон"),
        ("MOC_Gene_PsyManaLink.label", "пси-мана симбиоз"),
    ])
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "XenotypeDef" / "Concordance_Xenotype_RU.xml", [
        ("MOC_Xenotype_ShadowMage.label", "теневой маг"),
        ("MOC_Xenotype_Peacekeeper.label", "миротворец"),
    ])
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "ThingDef" / "Concordance_Things_RU.xml", thing_ru + [
        ("MOC_DraftingTable.label", "чертёжный стол рун"),
        ("MOC_OpticsBench.label", "стол оптика"),
        ("MOC_ReactionTable.label", "реакционный стол"),
        ("MOC_FumeHood.label", "вытяжной шкаф"),
        ("MOC_GuardPost.label", "караульный пост"),
        ("MOC_Odyssey_VacuumDome.label", "вакуум-купол Одиссеи"),
        ("MOC_Odyssey_RiftSurveyor.label", "картограф разломов"),
        ("MOC_RoyalManaCrown.label", "корона Конкорданса"),
        ("MOC_ImperialLicenseScroll.label", "имперский свиток помилования"),
    ])
    u2.append_def_injected(ROOT / "Languages" / "Russian" / "DefInjected" / "MainButtonDef" / "Concordance_MainButton_RU.xml", [
        ("MOC_MainTab_Concordance.label", "конкорданс"),
    ])
    print("V3 expansion generated cleanly!")


if __name__ == "__main__":
    main()
