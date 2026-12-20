# MANA ODYSSEY: Concordance — Матрица совместимости V9.0

## 1. Обязательные зависимости
- **RimWorld:** `1.6` / `1.7`
- **Harmony** (`brrainz.harmony`)
- **Royalty** (`Ludeon.RimWorld.Royalty`) — требуется базовым `MANA ODYSSEY`
- **MANA ODYSSEY** (`JellyCreative.AManaOdyssey`, Steam Workshop `3846855664`)

## 2. Опциональные DLC и безопасное поведение
Все проверки выполняются через `ModsConfig.IsActive(...)` / `ModLister.GetActiveModWithIdentifier(...)` + отдельные переключатели в `ConcordanceV9Settings`:
- **Ideology** (`Ludeon.RimWorld.Ideology`) — отключаемо, не ломает загрузку без DLC.
- **Biotech** (`Ludeon.RimWorld.Biotech`) — гены/наследственность/механоиды активируются только при наличии DLC и включённом модуле.
- **Anomaly** (`Ludeon.RimWorld.Anomaly`) — содержание сущностей/биоферрит/монолит не ломают сюжетную прогрессию Anomaly.
- **Odyssey** (`Ludeon.RimWorld.Odyssey`) — грави-двигатели/вакуум/астральная навигация активируются безопасно без жёсткой зависимости.

### Кросс-DLC комбинации (8 проверок в `ConcordanceV9DLC`)
1. `Royalty + Biotech` — Имперская программа магических ксенотипов.
2. `Royalty + Ideology` — Магическая государственная религия.
3. `Biotech + Anomaly` — Исследование аномальных магических генов.
4. `Anomaly + Odyssey` — Космическая лаборатория содержания сущностей.
5. `Odyssey + Royalty` — Имперская летающая магическая крепость.
6. `Odyssey + Biotech` — Мобильная фабрика големов и механоидов.
7. `Ideology + Anomaly` — Культ магических сущностей.
8. `Biotech + Ideology` — Идеологическое отношение к наследственным магам.

## 3. Сторонние моды и совместимость сохранений
- Существующие патчи `Patches_PrisonLabor.xml`, `Patches_Traders.xml`, `Patches_DLC.xml`, `Patches_StorageAndFurniture.xml` сохраняются без изменений.
- Миграция сохранений из **V7 / V8 → V9**: отсутствие узлов `v9_*` обрабатывается значениями по умолчанию; ни один `defName`, `packageId` или ключ существующих сериализуемых полей V7/V8 не переименован.
- **Известные ограничения:**
  - В Linux-песочнице отсутствует RimWorld + `.NET 8 SDK` + `AManaOdyssey.dll`, поэтому компиляция `Assemblies/ManaOdysseyConcordance.dll` и запуск 30 игровых QA-сценариев требуют локальной среды Windows.
  - `Source/Legacy/` намеренно исключён из сборки (содержит старые дубли 259 классов).
