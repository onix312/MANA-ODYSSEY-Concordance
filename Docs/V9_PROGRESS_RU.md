# MANA ODYSSEY: Concordance V9.0 — Прогресс

Версия текущей сборки: **`9.0.0-alpha.3`**  
Рабочая ветка: **`arena/ebdbd803-mana-odyssey-concordance`** (PR #7, база `origin/main` = `d558b81`)

## Завершённые этапы (`15 / 46` утверждённых механик — `IMPLEMENTED` / `STATIC_TESTED`)
- **Stage 0** (аудит и починка базы: удалён дубль `.csproj`, прилинкованы 7 `Source/Concordance*.cs`, добавлены 54 EN-ключа `MO_Path_*`, `validate_mod.py` → `0` ошибок).
- **Stage 1 (`alpha.1`)** — 38 модулей, 9 пресетов, зависимости/`[R]`, 5 DLC + 8 синергий, `GameComponent_ConcordanceV9` (схема `v9`, миграция V7/V8→V9, кэш магов, профилировщик).
- **Stage 2 (`alpha.1`)** — Механики **01–05** (`ConcordanceV9CoreMechanics.cs`, `Hediffs_V9_Core.xml`, `Recipes_V9_Core.xml`).
- **Stage 3 (`alpha.2`)** — Механики **16–20** (`ConcordanceV9EducationAndHeredity.cs`, `Hediffs_V9_Education.xml`).
- **Stage 4 (`alpha.3`)** — Механики **06–10** (`ConcordanceV9MagicCraft.cs`, `Hediffs_V9_MagicCraft.xml`):
  - **06** Мета-конструктор поверх реального `GameComponent_Spellforge.BookOf(pawn)` (5 профилей + калибровка 0–3).
  - **07** Отслеживание стихийных реакций поверх `ManaOdyssey.Reactions.NatureOf` / `Between` (+1 очко чар за открытие).
  - **08** Эволюция отдельных заклинаний (ранги 0–5, 4 ветви).
  - **09** Руническое программирование поверх `MOC_ContourNode` (триггер/условие/действие, `MOC_V9_RuneWard`).
  - **10** Прерванное колдовство через Harmony Postfix на `ManaOdyssey.SpellRun.Cancel` (`MOC_V9_InterruptDaze`).

## Честный статус проверок
- **`STATIC_TESTED`:** `python3 scripts/validate_mod.py` (`0` ошибок), паритет RU/EN, 0 дублей `defName`, 0 кириллицы в `ConcordanceV9*.cs`, баланс скобок.
- **`COMPILED`:** **НЕ ВЫПОЛНЕНО** (нет `dotnet`/RimWorld/`AManaOdyssey.dll` в Linux-песочнице).
- **`RUNTIME_TESTED`:** **НЕ ВЫПОЛНЕНО** (требуется RimWorld 1.6/1.7 на Windows).

## Следующий этап
**Этап 5 — Механики 11–15:** активные дуэли, переработка доменов (`ManaDomain`/`DomainClashes`), боевые построения, перехват заклинаний, глубокая нелетальная сдача и плен (`ResolveUtility`).
