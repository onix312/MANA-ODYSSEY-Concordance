# MANA ODYSSEY: Concordance V9.0 — Прогресс

Версия текущей сборки: **`9.0.0-alpha.7`**  
Рабочая ветка: **`arena/ebdbd803-mana-odyssey-concordance`** (PR #7, база `origin/main` = `d558b81`)

## Завершённые этапы (`33 / 46` утверждённых механик — `IMPLEMENTED` / `STATIC_TESTED`)
- **Stage 0** — аудит, починка `.csproj` (7 `Source/Concordance*.cs`, удалён дубль), 54 EN `MO_Path_*`, `validate_mod.py` → `0` ошибок.
- **Stage 1 (`alpha.1`)** — 38 модулей, 9 пресетов, 5 DLC + 8 синергий, `GameComponent_ConcordanceV9`.
- **Stage 2 (`alpha.1`)** — Механики **01–05** (`ConcordanceV9CoreMechanics.cs`).
- **Stage 3 (`alpha.2`)** — Механики **16–20** (`ConcordanceV9EducationAndHeredity.cs`).
- **Stage 4 (`alpha.3`)** — Механики **06–10** (`ConcordanceV9MagicCraft.cs`).
- **Stage 5 (`alpha.4`)** — Механики **11–15** (`ConcordanceV9Combat.cs`).
- **Stage 6 (`alpha.5`)** — Механики **21–25** (`ConcordanceV9Industry.cs`).
- **Stage 7 (`alpha.6`)** — Механики **26, 28, 30** (`ConcordanceV9World.cs`, `Hediffs_V9_WorldPolitics.xml`).
- **Stage 8 (`alpha.7`)** — Механики **31–35** (`ConcordanceV9Politics.cs`, `Hediffs_V9_WorldPolitics.xml`).
- **UI:** 10 вкладок в ровной сетке `2×5` (`Window_ConcordanceV9`).

## Честный статус проверок
- **`STATIC_TESTED`:** `python3 scripts/validate_mod.py` (`0` ошибок), паритет RU/EN, 0 дублей `defName`, 0 кириллицы в `ConcordanceV9*.cs`, баланс скобок.
- **`COMPILED`:** **НЕ ВЫПОЛНЕНО** (нет `dotnet`/RimWorld/`AManaOdyssey.dll`).
- **`RUNTIME_TESTED`:** **НЕ ВЫПОЛНЕНО** (требуется RimWorld 1.6/1.7 на Windows).

## Следующий шаг (осталось всего `13 / 46` механик + доктрины/профессии!)
Этапы **9–12**:
- Этап 9: 36 (личность), 38 (сны), 39 (фамильяры)
- Этап 10: 41–45 (карманные миры, живые здания, 10 комнат, транспорт, мобильная база)
- Этап 11: 46–50 (наука, неизвестные артефакты, своя школа, 10 мегапроектов, 10 концовок)
- Этап 12: 10 доктрин колонии + гибриды + 20 профессий магов
