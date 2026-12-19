# Reference Copy of MANA ODYSSEY (`Poupun/ManaOdyssey`)

Эта папка хранит **облегчённую справочную копию** исходного кода и XML-определений базового мода **MANA ODYSSEY** (`Source/`, `Defs/`, `Languages/`, `Patches/`, `About/` — ~14 МБ без тяжёлых бинарных архивов `Assets.zip` и `.git`), чтобы удобнее разрабатывать, проверять API и поддерживать совместимость **Concordance**.

- **RimWorld не загружает эту папку** — `LoadFolders.xml` указывает только на корневой аддон (`Defs/`, `Patches/`, `Languages/`, `Assemblies/`, `Textures/`, `UI/`).
- **`ManaOdysseyConcordance.csproj` не компилирует файлы отсюда** — он расположен внутри `Source/ManaOdysseyConcordance/` и включает только `*.cs` рядом с собой.
- **Не редактируйте** файлы здесь: это зеркало для чтения и проверки сигнатур.
