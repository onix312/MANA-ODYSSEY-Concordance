# MANA ODYSSEY: Concordance — Матрица всех 46 утверждённых механик V9.0

> Сохраняется исходная нумерация. Механики **№27, №29, №37, №40** не входят в утверждённый объём.  
> Статусы: `IMPLEMENTED`, `COMPILED`, `STATIC_TESTED`, `RUNTIME_TESTED`, `BLOCKED`, `PLANNED`.  
> *(Ни один пункт не отмечается `COMPILED`/`RUNTIME_TESTED` без реальной сборки DLL и запуска RimWorld.)*

| № | Механика | Статус | Файлы / примечание |
|---|----------|--------|--------------------|
| 01 | Индивидуальная структура ядра | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9CoreMechanics.cs` (`CoreAnatomyState`), UI в `ConcordanceV9UI.cs` |
| 02 | Эволюция ядра (8 направлений) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9CoreMechanics.cs` (`CoreEvolutionPath`, все 8 уникальных механик) |
| 03 | Магические каналы организма | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9CoreMechanics.cs` + `Defs/Hediffs/Hediffs_V9_Core.xml` + `Defs/Recipes/Recipes_V9_Core.xml` |
| 04 | Способы восстановления маны (8) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9CoreMechanics.cs` (`ManaRecoveryPrefs`, редкий тик с кэшем) |
| 05 | Магическое старение | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9CoreMechanics.cs` (`MagicalAgingState`, защита от отриц. возраста) |
| 06 | Конструктор заклинаний (расширение `Spellforge`) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9MagicCraft.cs` (мета-профили + калибровка поверх `GameComponent_Spellforge.BookOf`) |
| 07 | Стихийные реакции (расширение `Reactions`) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9MagicCraft.cs` (`Reactions.NatureOf` / `Between`, открытия + очки чар) |
| 08 | Эволюция отдельных заклинаний | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9MagicCraft.cs` (`SpellEvolutionEntry`, ранги 0–5, 4 ветви) |
| 09 | Руническое программирование | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9MagicCraft.cs` (`RuneProgram` → реальные `MOC_ContourNode` + `MOC_V9_RuneWard`) |
| 10 | Прерванное колдовство | `IMPLEMENTED` / `STATIC_TESTED` | `HarmonyPatches.cs` (`SpellRun.Cancel`) → `ConcordanceV9MagicCraft.OnSpellCancelled` + `MOC_V9_InterruptDaze` |
| 11 | Активные магические дуэли | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Combat.cs` (`ActiveDuelRecord`, 3 правила, `MOC_V9_DuelMomentum`) |
| 12 | Переработка доменов (`ManaDomain`/`DomainClashes`) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Combat.cs` (публичный доступ `HediffComp_ManaDomain`, усиление радиуса/силы) |
| 13 | Магические построения | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Combat.cs` + `Hediffs_V9_Combat.xml` (4 формации) |
| 14 | Перехват заклинаний | `IMPLEMENTED` / `STATIC_TESTED` | `HarmonyPatches.cs` (`SpellRun.Release` prefix) → `TryInterceptHostileRelease` |
| 15 | Сдача и нелетальный плен | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Combat.cs` (интеграция с `ResolveUtility.ComputeResolve` / `TrySurrender`) |
| 16 | Магическая академия | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9EducationAndHeredity.cs` (5 курсов, экзамены, `MOC_V9_AcademyGraduate`, связь с `MOC_Academy*` и V6) |
| 17 | Наставничество | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9EducationAndHeredity.cs` (`MentorPairRecord`, `MOC_V9_MentoredBond`, +очки чар) |
| 18 | Способы пробуждения магии (12) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9EducationAndHeredity.cs` (12 путей поверх `AwakeningAndControlUtil`) |
| 19 | Магическая грамотность | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9EducationAndHeredity.cs` (`LiteracyState`, 4 ранга, `MOC_V9_ArcaneLiteracy`) |
| 20 | Магическая наследственность (Biotech) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9EducationAndHeredity.cs` (`MagicGenes.Read`, прогноз пары, `MOC_V9_BloodlineResonance`) |
| 21 | Сеть распределения маны | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Industry.cs` (поверх `GameComponent_ConcordanceStorageNet` V8 и `MOC_ContourNode`) |
| 22 | Магические производственные цепочки | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Industry.cs` (4 безэлектрические цепочки, спавн предметов) |
| 23 | Конструктор големов | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Industry.cs` (`GolemUnitRecord`, 4 роли включая синхронизацию V8) |
| 24 | Развивающиеся артефакты | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Industry.cs` (`CompArtefact`-aware, `MOC_V9_ArtifactResonance`) |
| 25 | Динамическая магическая экономика | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Industry.cs` (суточные индексы спроса + контракты) |
| 26 | Глобальная карта потоков маны | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9World.cs` (6 потоков по seed мира, сонастройка питает сеть маны) |
| 28 | Эволюция магических животных | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9World.cs` + `MOC_V9_ArcaneBeast` (уровни 1–4) |
| 30 | Экспедиции и подземелья | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9World.cs` (4 локации, награды серебром/кристаллами/грамотностью/очками) |
| 31 | Переработка Совета магов (6 фракций) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Politics.cs` (6 фракций, репутация, снижение розыска Совета) |
| 32 | Собственные законы колонии | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Politics.cs` + `MOC_V9_LawHarmony` (6 указов) |
| 33 | Магические расследования | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Politics.cs` (`ActiveInvestigationRecord`, 4 улики, вердикт) |
| 34 | Тайные организации | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Politics.cs` (3 ордена, тайные операции) |
| 35 | Динамическое развитие фракций | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Politics.cs` (`Find.FactionManager.AllFactionsVisible`, суточная симуляция) |
| 36 | Магическая личность | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Life.cs` (6 архетипов, вывод из черт RimWorld, ур. 1–5) |
| 38 | Совместные сновидения | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Life.cs` + `MOC_V9_DreamHarmony` (6 типов снов, авто и ручное сплетение) |
| 39 | Фамильяры | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Life.cs` + `MOC_V9_FamiliarBond` (6 форм, ранги 1–3, питание) |
| 41 | Карманные измерения | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Spaces.cs` (4 измерения, стабильность, перенос серебра) |
| 42 | Живые здания | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Spaces.cs` + `MOC_V9_LivingSanctum` (резонанс от сети V8, ур. 1–5) |
| 43 | Специализированные комнаты (10) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Spaces.cs` (10 типов комнат, освящение, бонусы `GetRoom()`) |
| 44 | Магический транспорт | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Spaces.cs` + `MOC_V9_ArcaneTransit` (4 режима, телепорт/груз) |
| 45 | Мобильная магическая колония | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Spaces.cs` (переключение режима, заряд, синергия Odyssey) |
| 46 | Экспериментальная наука | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Endgame.cs` + `MOC_V9_RelicInsight` + `V7Reflect.BoostCurrentResearch` |
| 47 | Неизвестные артефакты | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Endgame.cs` (поиск и пошаговая расшифровка реликвий) |
| 48 | Создание собственной школы | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Endgame.cs` + `MOC_V9_CustomSchoolAura` (4 фокуса, ранги 1–5) |
| 49 | Магические мегапроекты (10) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Endgame.cs` (10 мегапроектов, рост ёмкости энергосети и очки чар) |
| 50 | Множественные концовки (10) | `IMPLEMENTED` / `STATIC_TESTED` | `ConcordanceV9Endgame.cs` (10 финалов с проверкой условий и письмом) |

## Дополнительные сквозные требования (Этапы 1 и 12)
- 38 переключаемых категорий настроек + 9 пресетов: **`IMPLEMENTED` / `STATIC_TESTED`** (`ConcordanceV9Core.cs`, 38/38 активны)
- Детектор 5 DLC + 8 кросс-DLC синергий: **`IMPLEMENTED` / `STATIC_TESTED`** (`ConcordanceV9Core.cs` + `ConcordanceV9Society.cs`)
- 10 доктрин колонии + 6 гибридов: **`IMPLEMENTED` / `STATIC_TESTED`** (`ConcordanceV9Society.cs` + `MOC_V9_DoctrineBuff`)
- 20 магических профессий: **`IMPLEMENTED` / `STATIC_TESTED`** (`ConcordanceV9Society.cs` + `MOC_V9_ProfessionMastery`)
- Связанная сеть хранилищ V8 + 10 хранилищ + 9 мебели + 12 исследований: **`IMPLEMENTED` / `STATIC_TESTED`** (PR #6, `d558b81`)
