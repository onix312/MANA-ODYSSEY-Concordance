# Прогресс разработки V9.0 «Эпоха магии»

- **Текущая версия:** `9.0.0-alpha.11` (ветка `arena/ebdbd803-mana-odyssey-concordance`, PR #7)
- **Реализовано механик:** **`46 / 46`** утверждённых (исключённые №27, №29, №37, №40 не добавлялись)
- **Переключаемых модулей:** **`38 / 38`** (`ConcordanceV9Core.cs`)
- **Этапы 0–12:** **`DONE (STATIC_TESTED)`**
  - Этапы 0–6: см. коммиты `8322dca` (`alpha.1`), `b6f5270` (`alpha.2`), `90131df` (`alpha.3`), `5d7c6b4` (`alpha.4`), `0449c1f` (`alpha.5`).
  - Этапы 7–8 (`242bae1`, `alpha.6`/`alpha.7`): №26, 28, 30, 31–35 (`ConcordanceV9World.cs`, `ConcordanceV9Politics.cs`).
  - Этап 9 (`alpha.8`): №36, 38, 39 (`ConcordanceV9Life.cs`, `Hediffs_V9_LifeSpaces.xml`).
  - Этап 10 (`alpha.9`): №41–45 (`ConcordanceV9Spaces.cs`, `Hediffs_V9_LifeSpaces.xml`).
  - Этап 11 (`alpha.10`): №46–50 (`ConcordanceV9Endgame.cs`, `Hediffs_V9_Endgame.xml`).
  - Этап 12 (`alpha.11`): 10 доктрин + 6 гибридов + 20 профессий + 8 кросс-DLC бонусов (`ConcordanceV9Society.cs`, `Hediffs_V9_Endgame.xml`).
- **UI:** 12 вкладок в ровной сетке **`2×6`** (`ConcordanceV9UI.cs`, `1509` строк).
- **Статический статус (`STATIC_TESTED`):**
  - `python3 scripts/validate_mod.py`: **`145 XML`, `1075 defName` (`0` дублей), `0 error(s), 1 warning(s)`** (`/tmp/mo_vfx_names.txt`).
  - Ключи: `Concordance_V9` **`552 / 552`** RU/EN (`diff=[]`), `Concordance_Paths` **`54 / 54`** RU/EN.
  - C#: `13` файлов `ConcordanceV9*.cs`, **`7315` строк**, `0` кириллицы, `100%` баланс скобок, `13/13` enum-групп переведены на RU/EN, `11/11` `ProcessRareTick` подключены.
- **Оставшиеся этапы:** Этап 13 (графика предметов/иконок заклинаний), Этап 14 (баланс/QA 1–30 в игре), Этап 15 (`build.bat` компиляция DLL + проверка архива на Windows).
- **`COMPILED` / `RUNTIME_TESTED`:** **НЕ ВЫПОЛНЕНО** (в Linux-песочнице нет `dotnet`, RimWorld и `AManaOdyssey.dll`).
