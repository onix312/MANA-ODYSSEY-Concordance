# MANA ODYSSEY: Concordance V9.0 — Прогресс

Версия текущей сборки: **`9.0.0-alpha.4`**  
Рабочая ветка: **`arena/ebdbd803-mana-odyssey-concordance`** (PR #7, база `origin/main` = `d558b81`)

## Завершённые этапы (`20 / 46` утверждённых механик — `IMPLEMENTED` / `STATIC_TESTED`)
- **Stage 0** (аудит и починка базы, `validate_mod.py` → `0` ошибок).
- **Stage 1 (`alpha.1`)** — 38 модулей, 9 пресетов, 5 DLC + 8 синергий, `GameComponent_ConcordanceV9` (V7/V8→V9 миграция, кэш магов, профилировщик).
- **Stage 2 (`alpha.1`)** — Механики **01–05** (`ConcordanceV9CoreMechanics.cs`, `Hediffs_V9_Core.xml`, `Recipes_V9_Core.xml`).
- **Stage 3 (`alpha.2`)** — Механики **16–20** (`ConcordanceV9EducationAndHeredity.cs`, `Hediffs_V9_Education.xml`).
- **Stage 4 (`alpha.3`)** — Механики **06–10** (`ConcordanceV9MagicCraft.cs`, `Hediffs_V9_MagicCraft.xml`).
- **Stage 5 (`alpha.4`)** — Механики **11–15** (`ConcordanceV9Combat.cs`, `Hediffs_V9_Combat.xml`):
  - **11** Активные дуэли (3 правила, пошаговые раунды, `MOC_V9_DuelMomentum`).
  - **12** Переработка доменов через публичный `HediffComp_ManaDomain` (без обращения к `internal ManaDomain.Active`).
  - **13** 4 боевые формации (`AegisLine`, `ArcaneLance`, `MeditationCircle`, `InterceptWeb`).
  - **14** Перехват вражеских заклинаний (Harmony Prefix на `SpellRun.Release`).
  - **15** Нелетальная сдача и плен поверх `ResolveUtility`.

## Честный статус проверок
- **`STATIC_TESTED`:** `python3 scripts/validate_mod.py` (`0` ошибок), паритет RU/EN, 0 дублей `defName`, 0 кириллицы в `ConcordanceV9*.cs`, баланс скобок.
- **`COMPILED`:** **НЕ ВЫПОЛНЕНО** (нет `dotnet`/RimWorld/`AManaOdyssey.dll`).
- **`RUNTIME_TESTED`:** **НЕ ВЫПОЛНЕНО** (требуется RimWorld 1.6/1.7 на Windows).

## Следующий этап
**Этап 6 — Механики 21–25:** энергосеть маны поверх V8 хранилищ, безэлектрические цепочки производства, конструктор големов, развивающиеся артефакты, динамическая экономика.
