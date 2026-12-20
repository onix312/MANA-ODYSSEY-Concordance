# MANA ODYSSEY: Concordance V9.0 — Прогресс

Версия текущей сборки: **`9.0.0-alpha.5`**  
Рабочая ветка: **`arena/ebdbd803-mana-odyssey-concordance`** (PR #7, база `origin/main` = `d558b81`)

## Завершённые этапы (`25 / 46` утверждённых механик — `IMPLEMENTED` / `STATIC_TESTED`)
- **Stage 0** — аудит, починка `.csproj` (7 файлов `Source/Concordance*.cs`, удалён дубль), 54 EN `MO_Path_*`, `validate_mod.py` → `0` ошибок.
- **Stage 1 (`alpha.1`)** — 38 модулей, 9 пресетов, 5 DLC + 8 синергий, `GameComponent_ConcordanceV9`.
- **Stage 2 (`alpha.1`)** — Механики **01–05** (`ConcordanceV9CoreMechanics.cs`).
- **Stage 3 (`alpha.2`)** — Механики **16–20** (`ConcordanceV9EducationAndHeredity.cs`).
- **Stage 4 (`alpha.3`)** — Механики **06–10** (`ConcordanceV9MagicCraft.cs`).
- **Stage 5 (`alpha.4`)** — Механики **11–15** (`ConcordanceV9Combat.cs`).
- **Stage 6 (`alpha.5`)** — Механики **21–25** (`ConcordanceV9Industry.cs`, `Hediffs_V9_Industry.xml`):
  - **21** Сеть распределения маны (интеграция с реальным `GameComponent_ConcordanceStorageNet` V8 и `MOC_ContourNode`).
  - **22** 4 безэлектрические производственные цепочки.
  - **23** Конструктор големов (4 роли, в т.ч. курьер синхронизации V8 хранилищ).
  - **24** Развивающиеся артефакты (`CompArtefact`-aware, `MOC_V9_ArtifactResonance`).
  - **25** Динамическая магическая экономика (суточные курсы + реальные контракты).
- **UI:** 2-рядная панель вкладок (9 вкладок без обрезки длинных RU подписей на `1366x768`).

## Честный статус проверок
- **`STATIC_TESTED`:** `python3 scripts/validate_mod.py` (`0` ошибок), паритет RU/EN, 0 дублей `defName`, 0 кириллицы в `ConcordanceV9*.cs`, баланс скобок.
- **`COMPILED`:** **НЕ ВЫПОЛНЕНО** (нет `dotnet`/RimWorld/`AManaOdyssey.dll`).
- **`RUNTIME_TESTED`:** **НЕ ВЫПОЛНЕНО** (требуется RimWorld 1.6/1.7 на Windows).

## Следующий этап
**Этап 7 — Механики 26, 28, 30:** глобальная карта потоков маны, эволюция магических животных, процедурные экспедиции/подземелья (затем Этапы 8–12).
