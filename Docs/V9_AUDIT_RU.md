# MANA ODYSSEY: Concordance — V9.0 Аудит репозитория (Stage 0)

Дата аудита: **2026-12-20**  
Базовый коммит (`origin/main`): **`d558b81`** (после merge PR #6)  
Рабочая ветка сессии: **`arena/ebdbd803-mana-odyssey-concordance`**  
*(Примечание: платформа Arena привязывает сессию строго к текущей рабочей ветке, поэтому отдельная ветка `feature/concordance-v9-age-of-magic` не создавалась.)*

## 1. История последних PR (merged)
| PR | Заголовок | Merge commit |
|----|-----------|--------------|
| #1 | MANA ODYSSEY: Concordance v7.0 FINAL | `b0d2017` |
| #2 | Fix ManaOdyssey.ManaCast using, SpellEffect radius fields & Windows build.bat | `7863200` |
| #3 | Fix ~42 C# compile errors | `3dbe0d8` |
| #4 | Flatten build.bat to single-line CMD | `e84c1da` |
| #5 | Fix final 8 C# compile errors (0 warnings) | `b082a6e` |
| #6 | V8 linked storage network, furniture & research + AI art overhaul (72/72 medallions, 106/106 buildings) | `d558b81` |

## 2. Критические находки аудита Stage 0

### 2.1. Дублирующиеся `.csproj` и потерянные 7 файлов `Source/*.cs`
- В репозитории присутствовали **два** `.csproj`:
  - `Source/ManaOdysseyConcordance/ManaOdysseyConcordance.csproj` — **актуальный**, на него указывают `build.bat` и `build.sh`.
  - `Source/ManaOdysseyConcordance.csproj` — **устаревшая ловушка**: при `EnableDefaultCompileItems=true` он одновременно включал `Source/ManaOdysseyConcordance/*.cs`, `Source/Legacy/*.cs` (259 дублирующих классов) и корневые `Source/*.cs`.
- **Исправлено в Stage 0:**
  - Устаревший `Source/ManaOdysseyConcordance.csproj` удалён.
  - В `Source/ManaOdysseyConcordance/ManaOdysseyConcordance.csproj` явно подключены 7 корневых файлов `v7.3` (1 351 строка, 0 конфликтов имён с `Source/ManaOdysseyConcordance/`):
    - `ConcordanceCapstones.cs` (`SpellEffect_ConcordanceCapstone`)
    - `ConcordanceCastVisuals.cs` (`ConcordanceCastVisuals`, patch `SpellRun.Fire`)
    - `ConcordanceDelayed.cs` (`ConcordanceDelayed`, `DelayedSeal`, `WoundRecord`, `PositionRecord`)
    - `ConcordanceGlyphs.cs` (`ConcordanceGlyphs`)
    - `ConcordanceMastery.cs` (partial `SpellEffect_ConcordanceTechnique`)
    - `ConcordancePresentationFix.cs` (`SpellIcons.IsTile`/`Coloured` + RU DefInjected)
    - `ConcordanceTechniques.cs` (partial `SpellEffect_ConcordanceTechnique`)
  - `Source/Legacy/` **не компилируется** и сохранён только как историческая справка (259/259 классов уже перекрываются актуальным каталогом).

### 2.2. Пропущенная английская локализация (`54` ключа `MO_Path_*`)
- `Languages/Russian/Keyed/Concordance_Paths_RU.xml` содержал 54 ключа `MO_Path_*`, отсутствовавших в `Languages/English/Keyed/`.
- **Исправлено в Stage 0:** создан `Languages/English/Keyed/Concordance_Paths_EN.xml` (54/54 ключей).

### 2.3. Устаревшая DLL и ограничения среды сборки
- `Assemblies/ManaOdysseyConcordance.dll` (`328K`) собран **до** PR #6 и **до** V9.
- В текущей Linux-песочнице отсутствуют `dotnet`, `mono`, `csc`, RimWorld Managed DLL и `AManaOdyssey.dll`.
- **Статус компиляции:** все новые C#-модули имеют статус **`IMPLEMENTED` / `STATIC_TESTED`**, но **не `COMPILED` и не `RUNTIME_TESTED`**, пока не будет выполнен `build.bat` на Windows и тест в RimWorld 1.6/1.7.

### 2.4. Валидатор `scripts/validate_mod.py`
- До Stage 0: **144 ошибки, 1 предупреждение** (`90` — `SpellEffect_ConcordanceTechnique`/`Capstone` не сканировались в `Source/*.cs`; `54` — отсутствие EN `MO_Path_*`; `1 WARN` — отсутствует `/tmp/mo_vfx_names.txt`).
- После исправлений Stage 0 валидатор сканирует ровно те же файлы, что и `.csproj` (без `Source/Legacy/`).

## 3. Объём существующего контента
- **XML:** `133` файла, `1 043` локальных def, `3 575` базовых def `MANA ODYSSEY`, `456` классов `MANA ODYSSEY`.
- **C# (`Source/ManaOdysseyConcordance/`):** 19 файлов (~10 800 строк) + 7 файлов `Source/*.cs` (1 351 строка).
- **Графика:** `About/Preview.png` (1/1), `UI/Concordance_Icon.png` (1/1), медальоны `72/72` (`144` зеркальных PNG), здания `106/106`, предметы `1/135` (`MOC_AnomalyVoidTether.png`), иконки заклинаний `0/317`.
- **Исследования:** 3 вкладки (`MOC_Concordance`, `MOC_Concordance_DLC`, `MOC_Concordance_Logistics`), `44` проекта.

## 4. Проверенные API оригинального MANA ODYSSEY (`Reference/ManaOdyssey/Source/AManaOdyssey/`)
| Подсистема | Реальный класс / namespace | Ключевые проверенные члены |
|------------|----------------------------|----------------------------|
| Ядро маны | `ManaOdyssey.Core.CompManaCore` (`Core/CompManaCore.cs`, 1366L) | `IsMage`, `Meditating`, `Refined`, private `float refined`, `StageAndThrough(out float)`, `StageCapNow()`, `StageCapFor(Pawn)`, `LevelOf(SpellDef)`, `Notify_SpellCast(SpellDef, bool)`, `CanAttune(string)`, `Attune(string)`, `Awaken(bool)`, `Learn(MagicTree, MagicTree.Node)`, `LearnForged(SpellDef, int)`, `DevAddPoints(int)` |
| Стадии ядра | `ManaOdyssey.Core.CoreStage` (`Core/CoreStage.cs`, 66L) | `HoursFor(int)`, `HoursTo(int)`, `At(float, out float)`, `Band(int)`, `Phase(int)`, `Label(int)` |
| Дерево магии | `ManaOdyssey.MagicTreeDef`, `ManaOdyssey.Core.MagicTree` | `For(string)`, `NodeOf(SpellDef)`, `NodeById(string)`, `StageFor(Node)`, `CostOf(Node)`, `MaxLevelOf(Node)`, `Open(Func<Node,int>, Node)` |
| Сродства и черты | `ManaOdyssey.Core.MagicTraitDef`, `Affinities`, `AffinityBook`, `MagicStatDefOf` | `Get(string)`, `WeightOf(Info)`, `OddsOf(string)`, `Label(string)`, `KindLabel(Kind)`, `Stars(Info)` |
| Гены | `ManaOdyssey.Core.Gene_Magic`, `MagicGenes`, `MagicGenes_Inherit` | `IsMagic(GeneDef)`, `AffinityOf(GeneDef)`, `Read(Pawn, out bool, out string)`, `Family(string)`, `InFamily(string, string)` |
| Связь маны | `ManaOdyssey.Core.HediffComp_ManaLink` | `CompPostTickInterval`, `moLinkPaid` |
| Колдовство | `ManaOdyssey.CompManaCast`, `SpellRun`, `SpellDef`, `ManaCastUtility` | `Mana`, `MaxMana`, `SetMana(float)`, `CastMark="cast"`, `SpellRun.Fire(string, SpellMoment, bool)`, `SpellRun.map`, `SpellRun.caster` |
| Домены | `ManaOdyssey.ManaDomain`, `HediffComp_ManaDomain`, `DomainClashes` | `Covers(IntVec3)`, `IsDomain(SpellDef)`, `DomainClashes.Lost`, `DomainClashes.Tick(Map)` |
| Антимагия | `ManaOdyssey.AntiMagic`, `MapComponent_AntiMagic` | `IsAntiMagic(string)`, `IsAntiMagicMage(Pawn)`, `IsMagic(Thing)`, `Unmake(Thing)`, `IsMagicHediff(Hediff)`, `Strip(Pawn, bool, bool)` |
| Реакции | `ManaOdyssey.Reactions` | `Nature`, `Kind`, `Between(Nature, Nature)`, `NatureOf(string)`, `Split(string, out string)`, `Struck(...)` |
| Совет / Розыск | `ManaOdyssey.Council.GameComponent_MagicCouncil`, `GameComponent_Notoriety` | `Of(Pawn)`, `RollAffinity()`, `Cast(Pawn, SpellDef)`, `Forbidden(SpellDef)`, `Raise(Pawn, float, string)`, `Demand(...)` |
| Кузница чар | `ManaOdyssey.Forge.Spellforge`, `SpellComposer`, `GameComponent_Spellforge` | `Form`, `SpellLink`, `SpellRecipe`, `Compose(SpellRecipe)`, `BookOf(Pawn)`, `Inscribe(SpellRecipe, Pawn)` |
| Крафт / Артефакты | `ManaOdyssey.Crafting.WorkGiver_ManaCrucible`, `ManaOdyssey.Artefacts.CompArtefact` | `CanAttune(Pawn, string)`, `Spend()`, `Gives(SpellDef)`, `Refusal(SpellDef)` |
| ИИ / VFX / Настройки | `ManaCastAI`, `VfxPlayer`, `SettingsRegistry`, `SettingsPresets` | `RoleOf(SpellDef)`, `CanAutoCast(SpellDef)`, `Tick(Map)`, `SettingsTab`, `SettingsPreset` |
| UI | `ManaOdyssey.Hud.SpellIcons` (`UI/MagicTreeTex.cs`) | `For(SpellDef)`, `IsTile(SpellDef)`, `Coloured(SpellDef, float)` |
