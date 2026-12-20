# MANA ODYSSEY: Concordance V9.0 — Прогресс

Версия текущей сборки: **`9.0.0-alpha.1`**  
Рабочая ветка: **`arena/ebdbd803-mana-odyssey-concordance`** (база `origin/main` = `d558b81`)

## Завершённые этапы
- **Stage 0 (аудит и исправление базы) — `STATIC_TESTED`:**
  - Проверен реальный API `Reference/ManaOdyssey/Source/AManaOdyssey/` (27 ключевых файлов).
  - Удалён устаревший дублирующийся `Source/ManaOdysseyConcordance.csproj` (ловушка с `Source/Legacy/`, 259 дублей).
  - Явно подключены 7 потерянных корневых файлов `Source/Concordance*.cs` в `Source/ManaOdysseyConcordance/ManaOdysseyConcordance.csproj`.
  - Добавлен `Languages/English/Keyed/Concordance_Paths_EN.xml` (54 недостающих ключа `MO_Path_*`).
  - Обновлён `scripts/validate_mod.py` — **0 ошибок** (было 144!).
  - Созданы 5 документов: `V9_AUDIT_RU.md`, `V9_ARCHITECTURE_RU.md`, `V9_ROADMAP_RU.md`, `V9_COMPATIBILITY_RU.md`, `V9_FEATURE_MATRIX_RU.md`.
- **Stage 1 (модульное ядро V9) — `IMPLEMENTED` / `STATIC_TESTED`:**
  - `Source/ManaOdysseyConcordance/ConcordanceV9Core.cs`: 38 категорий модулей, 9 пресетов, проверка зависимостей и предупреждения `[R]`, `ConcordanceV9DLC` (5 DLC + 8 кросс-DLC синергий), `GameComponent_ConcordanceV9` (схема `v9`, миграция V7/V8→V9, плоская сериализация `PawnV9Record`, кэш магов на редком тике, профилировщик разработчика).
- **Stage 2 (Механики 01–05 + UI + XML + RU/EN) — `IMPLEMENTED` / `STATIC_TESTED`:**
  - `Source/ManaOdysseyConcordance/ConcordanceV9CoreMechanics.cs`: 01 (5 анатомических частей ядра, ремонт/усиление), 02 (8 уникальных направлений эволюции + коллективный пул колонии), 03 (каналы организма + `HediffDef`/`RecipeDef`), 04 (8 методов восстановления маны с приоритетами), 05 (возраст, якорь молодости, долг, омоложение, передача долга).
  - `Source/ManaOdysseyConcordance/ConcordanceV9UI.cs`: адаптивное окно `Window_ConcordanceV9` (1366×768–2560×1440) + `Dialog_ConcordanceV9Modules` (все 38 переключателей).
  - `Defs/Hediffs/Hediffs_V9_Core.xml`, `Defs/Recipes/Recipes_V9_Core.xml`.
  - `Languages/Russian/Keyed/Concordance_V9_RU.xml` и `Languages/English/Keyed/Concordance_V9_EN.xml` (100% паритет ключей).
  - Точечные хуки в `ConcordanceMod.cs`, `ConcordanceUIV4.cs`, `HarmonyPatches.cs`, `About/About.xml`.

## Честный статус проверок
- `STATIC_TESTED`: `python3 scripts/validate_mod.py` + проверка паритета ключей RU/EN + XML well-formedness.
- `COMPILED`: **НЕ ВЫПОЛНЕНО** (в Linux-песочнице нет `dotnet` / RimWorld / `AManaOdyssey.dll`). Требуется `build.bat` на Windows.
- `RUNTIME_TESTED`: **НЕ ВЫПОЛНЕНО** (требуется запуск RimWorld 1.6/1.7).

## Оставшийся объём V9.0
- Этапы 3–14 (механики 06–50 без №27/29/37/40, 10 доктрин, 20 профессий, оставшиеся 134 предмета + 317 иконок заклинаний).
- Этап 15: сборка финальной DLL на Windows, QA-прогон 30 сценариев, упаковка релиза.
