# MANA ODYSSEY: Concordance V9.0 — Прогресс

Версия текущей сборки: **`9.0.0-alpha.2`**  
Рабочая ветка: **`arena/ebdbd803-mana-odyssey-concordance`** (PR #7, база `origin/main` = `d558b81`)

## Завершённые этапы
- **Stage 0 (аудит и починка базы) — `STATIC_TESTED`:**
  - Проверен реальный API `Reference/ManaOdyssey/Source/AManaOdyssey/`.
  - Удалён устаревший дублирующийся `Source/ManaOdysseyConcordance.csproj`.
  - Явно прилинкованы 7 потерянных файлов `Source/Concordance*.cs` в активный `.csproj`.
  - Добавлен `Languages/English/Keyed/Concordance_Paths_EN.xml` (54 ключа `MO_Path_*`).
  - `scripts/validate_mod.py`: **0 ошибок** (было 144!).
- **Stage 1 (модульное ядро, `alpha.1`) — `IMPLEMENTED` / `STATIC_TESTED`:**
  - `ConcordanceV9Core.cs`: 38 категорий, 9 пресетов, зависимости, предупреждения `[R]`, `ConcordanceV9DLC` (5 DLC + 8 кросс-DLC синергий), `GameComponent_ConcordanceV9` (схема `v9`, миграция V7/V8→V9, кэш магов, профилировщик).
- **Stage 2 (Механики 01–05, `alpha.1`) — `IMPLEMENTED` / `STATIC_TESTED`:**
  - `ConcordanceV9CoreMechanics.cs` + `Defs/Hediffs/Hediffs_V9_Core.xml` + `Defs/Recipes/Recipes_V9_Core.xml`: анатомия ядра (01), 8 эволюций (02), каналы/хирургия (03), 8 способов восстановления маны (04), магическое старение/долг/омоложение (05).
- **Stage 3 (Механики 16–20, `alpha.2`) — `IMPLEMENTED` / `STATIC_TESTED`:**
  - `ConcordanceV9EducationAndHeredity.cs` + `Defs/Hediffs/Hediffs_V9_Education.xml`:
    - **16** Магическая академия (5 направлений, экзамены, связь с `MOC_Academy*`/`MOC_ScrollTechniqueCabinet`/`MOC_ArchiveOfAllTime` и `GameComponent_ConcordanceV6`, диплом `MOC_V9_AcademyGraduate`).
    - **17** Наставничество (`MentorPairRecord`, связь обучения, бонус очков чар, `MOC_V9_MentoredBond`).
    - **18** 12 путей пробуждения магии поверх `AwakeningAndControlUtil` (включая работу по не-магам колонии в UI).
    - **19** Магическая грамотность (4 ранга, шанс ошибки перевода, «Изучать гримуары», `MOC_V9_ArcaneLiteracy`).
    - **20** Магическая наследственность с безопасной интеграцией `ManaOdyssey.Core.MagicGenes` (`Biotech`), прогнозом шанса потомства (100% / 50%) и `MOC_V9_BloodlineResonance`.
  - Вкладка `Академия и род` в `ConcordanceV9UI.cs` + плоская сериализация `PawnV9EduRecord` + `mentorPairs` в `ConcordanceV9Core.cs` (обратная совместимость с `alpha.1`/V7/V8 сохранена).
  - Полный паритет RU/EN ключей (`Concordance_V9_RU.xml` / `Concordance_V9_EN.xml`).

## Честный статус проверок
- **`STATIC_TESTED`:** `python3 scripts/validate_mod.py` + паритет RU/EN + баланс скобок + 0 дублей `defName` + 0 захардкоженной кириллицы в `ConcordanceV9*.cs`.
- **`COMPILED`:** **НЕ ВЫПОЛНЕНО** (нет `dotnet` / RimWorld / `AManaOdyssey.dll` в Linux-песочнице).
- **`RUNTIME_TESTED`:** **НЕ ВЫПОЛНЕНО** (требуется RimWorld 1.6/1.7 на Windows).

## Следующий этап
Этап 4: Механики **06–10** (глубокий конструктор заклинаний поверх `Spellforge`/`SpellComposer`, стихийные реакции поверх `MO.Reactions`, эволюция отдельных заклинаний, руническое программирование, прерванное колдовство).
