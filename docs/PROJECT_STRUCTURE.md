# Структура на проекта и къде се пише код

Този документ е практична карта на **текущия** код в `GlassGuide`. Проектът е Unity `6000.6.11f1` + URP. Целта е едно състояние, две гледки: `PhoneUiView` и `GlassesUiView` четат един и същ `UiState` и връщат действия (`UiCommand`) към Presenter-а.

> Ако в по-стари документи видите имена като `GuideHud.cs`, `UiFactory.cs`, `UiTheme.cs`, `ArrowNavigator.cs`, това са стари имена. Текущите файлове са посочени по-долу.

---

## 1. Как текат данните

```text
Runtime услуги (GpsService, PoiService, GuideController, ConnectionProcess, AppSettings)
        ↓
GlassGuidePresenter  →  UiState  →  PhoneUiView
        ↓                       ↘  GlassesUiView / InfoPanel
   UiCommand ← от PhoneUiView / GlassesUiView
```

- **Източник на истината:** `GlassGuidePresenter._state` от типа `UiState`.
- **Views не пазят логика/данни на приложението.** Те само показват `UiState` и пращат `UiCommand`.
- **Presenter-ът** превежда commands в реални действия: смяна на режим, избор на забележителност, настройки, TTS, retry и т.н.
- В режим `Glasses` Presenter-ът държи **и двете** гледки живи, когато телефонният екран трябва да остане controller; състоянието и тостовете отиват и до двете.
- XREAL повикванията са само в `Runtime/Bootstrap.cs`, под `#if UNITY_ANDROID && !UNITY_EDITOR`. Пакетът и sample-овете са за справка, не за редактиране.

---

## 2. Коренът на проекта

| Път | Какво е | Да пипаш ли? |
|---|---|---|
| `Assets/` | Реалните Unity ресурси и C# код | Да |
| `Packages/manifest.json` | Зависимости (URP, Input System, XREAL tarball, UI Toolkit Extensions) | Само ако сменяш пакет |
| `Packages/com.xreal.xr.tar.gz` | XREAL SDK | Не |
| `ProjectSettings/` | Настройки на проекта (Input Handling, Android и т.н.) | Чрез Unity Inspector |
| `docs/` | Markdown документация | Да |
| `Builds/`, `build/` | Генерирани APK/artifacts | Не |
| `Library/`, `Temp/`, `Logs/`, `UserSettings/` | Генерирани от Unity | Не |
| `.meta` файлове | Unity ID-та за ресурси | Не на ръка; премествай/преименувай от Unity |

В репото **няма checked-in `.sln`/`.csproj`**. Unity ги генерира, когато отвориш C# проект.

---

## 3. `Assets/GlassGuide/`

```text
Assets/GlassGuide/
├─ Runtime/                     ← игрова логика и услуги (player + editor)
│  ├─ Bootstrap.cs              ← стартира приложението без Inspector wiring
│  ├─ GlassGuidePresenter.cs    ← единствен мост между услуги и UI
│  ├─ GlassesPreviewController.cs ← editor-only preview логика (#if UNITY_EDITOR)
│  ├─ AppSettings.cs
│  ├─ GpsService.cs
│  ├─ PoiService.cs
│  ├─ GeoMath.cs
│  ├─ ConnectionProcess.cs
│  ├─ GuideController.cs
│  ├─ TtsService.cs
│  ├─ GuideLLM.cs
│  ├─ InfoPanel.cs
│  ├─ RouteData.cs
│  ├─ DiagnosticLog.cs
│  ├─ BuildInfo.cs              ← генерира се от BuildScript; не се редактира
│  ├─ EditorHeadLook.cs         ← editor-only head-look fallback
│  └─ GlassGuide.Runtime.asmdef
├─ UI/                          ← само UI слой
│  ├─ UiContract.cs             ← UiState, UiCommand, UiAction, IGlassGuideView
│  ├─ UiViewFactory.cs          ← избира PhoneUiView или GlassesUiView
│  ├─ PhoneUiView.cs            ← C# контролер за телефонния UI (UIElements)
│  ├─ GlassesUiView.cs          ← C# HUD за очила (uGUI + TextMeshPro)
│  ├─ NavGraphics.cs            ← Painter2D стрелка/миникарта/спинер за телефона
│  ├─ GlassGuide.UI.asmdef
│  ├─ Resources/
│  │  ├─ GlassGuidePhone.uxml   ← структура на телефонните екрани
│  │  ├─ GlassGuidePhone.uss    ← стилове за телефона
│  │  └─ GlassGuideTokens.uss   ← цветове/размери/шрифтове (CSS променливи)
│  └─ Icons/Heroicons/          ← MIT подмножество от Heroicons v2.1.5 (SVG)
├─ Editor/                      ← само Unity Editor; не влиза в player build
│  ├─ GlassesPreviewWindow.cs   ← менюто GlassGuide > Glasses Preview
│  ├─ GlassesPreviewComposite.shader ← URP additive HUD compositing
│  ├─ GlassesPreviewBackground.shader
│  ├─ GlassesPreviewComfort.shader
│  ├─ BuildScript.cs            ← GlassGuide > Build Android APK
│  ├─ AndroidManifestPostprocessor.cs
│  ├─ TmpEssentialsAutoImport.cs
│  ├─ HeroiconsImporter.cs      ← SVG-та се импортират като UI Toolkit Vector Image
│  └─ GlassGuide.Editor.asmdef
├─ Tests/EditMode/              ← EditMode тестове
│  └─ GlassGuide.Tests.EditMode.asmdef
└─ Fonts/                       ← празна/reserved папка; шрифтовете са TMP ресурси
```

Други важни пътища:

- `Assets/Scenes/SampleScene.unity` — минимална сцена; `Bootstrap` се създава сам при старт.
- `Assets/StreamingAssets/route.json` — опционален реален curated маршрут; празно/плацебо съдържание се игнорира.
- `Assets/Samples/XREAL XR Plugin/3.1.0/` — примери от пакета. **Само за четене**, не редактирай.

---

## 4. Къде се пише какво

### 4.1 Общо състояние / ново поле в UI-то

| Задача | Файл(ове) |
|---|---|
| Добави ново поле, което трябва да виждат и телефон, и очила | `UI/UiContract.cs` → `UiState` |
| Изчисли го от реални услуги | `Runtime/GlassGuidePresenter.cs` → `BuildState()` / `BuildLandmarkState()` |
| Покажи го на телефона | `UI/Resources/GlassGuidePhone.uxml` + `.uss` + `UI/PhoneUiView.cs` |
| Покажи го на очилата | `UI/GlassesUiView.cs` (и/или `Runtime/InfoPanel.cs` за факт-картата) |

Пример: нова линия “Speed” → `UiState.Speed` (полетата в `UiState` са PascalCase), попълва се в Presenter-а, после се чете в `Render(UiState state)` на двете гледки. Не слагай скоростта като поле само в `PhoneUiView`.

### 4.2 Действие/BUTTON/команда

| Задача | Файл(ове) |
|---|---|
| Ново действие | `UI/UiContract.cs` → `UiAction`, при нужда `UiCommand` |
| View го праща | `CommandRaised?.Invoke(new UiCommand(UiAction.X, index));` |
| Presenter го обработва | `Runtime/GlassGuidePresenter.cs` → `OnCommand(UiCommand)` |
| Ако сменя настройка | `Runtime/AppSettings.cs` + `SettingsChangedCallback` |

### 4.3 Телефонен UI

- **Структура/екрани:** `UI/Resources/GlassGuidePhone.uxml`.
- **Цветове, размери, padding, шрифтове:** `UI/Resources/GlassGuideTokens.uss` и `GlassGuidePhone.uss`.
- **Свързване с данни и събития:** `UI/PhoneUiView.cs`. Търси `Q<Label>("Име")` / `Q<Button>("Име")` по `name=` от UXML.
- **Векторна графика (стрелка, миникарта, спинер):** `UI/NavGraphics.cs` (Painter2D, без външни картинки).
- **Иконки:** `UI/Icons/Heroicons/*.svg` се ползват през USS (`background-image`). Иконите в бутоните са отделни flex елементи с фиксиран размер; `Editor/HeroiconsImporter.cs` импортира SVG като UI Toolkit Vector Image. Не редактирай `.meta` на ръка.
- **UI Toolkit Extensions:** `StepProgressBar` и `NotificationBadge` са от `com.unity.uitoolkitextensions`; общият stylesheet е свързан в UXML, а `GlassGuide.UI.asmdef` референцира `UnityUIToolkitExtensions`.
- Името на файла в `Resources/` е част от кода: `Resources.Load<VisualTreeAsset>("GlassGuidePhone")`. Не го преименувай без да смениш и C#.

### 4.4 Glasses HUD

- **Основен HUD:** `UI/GlassesUiView.cs`. Създава WorldSpace canvas `1920x1080`, TMP текстове, генерирани спрайтове, дампена стрелка, миникарта, quality chip, fading info line и centered waiting spinner.
- **Интерактивен интерфейс:** `UI/Resources/GlassGuidePhone.uxml` споделя имената на екраните и бутоните; `GlassGuidePhone.uss` задава портретния телефонен вид, а `GlassGuideGlasses.uss` независимо задава landscape вида за 1920x1080. И двата изпращат едни и същи `UiAction` команди.
- **Факти за забележителност:** `Runtime/InfoPanel.cs` — отделна world-space карта, включва се само в GLASSES.
- **Режим/камера/head-tracking:** `Runtime/Bootstrap.cs`.
- **Стойности, които HUD показва:** винаги идват от `UiState`, не от GPS директно.
- Черното е прозрачно за optical see-through; избягвай големи светли запълвания и center clutter.

### 4.5 Preview (само в Editor)

- Меню: **GlassGuide > Glasses Preview** → `Editor/GlassesPreviewWindow.cs`.
- Симулация/композиране: `Runtime/GlassesPreviewController.cs`, но целият файл е под `#if UNITY_EDITOR`, затова не влиза в player build.
- Шейдъри: `Editor/GlassesPreviewComposite.shader`, `GlassesPreviewBackground.shader`, `GlassesPreviewComfort.shader`. Composite-ът е URP/HLSL additive с fallback към обикновен alpha.
- Ако сменяш HUD layout, затвори и отвори прозореца на preview, за да се рестартира capture-ът.

### 4.6 Логика, настройки, тестове

- Реални услуги и state machine: `Runtime/GpsService.cs`, `PoiService.cs`, `GeoMath.cs`, `ConnectionProcess.cs`, `GuideController.cs`, `TtsService.cs`, `GuideLLM.cs`.
- Настройки: `Runtime/AppSettings.cs` (PlayerPrefs; mock GPS се игнорира в player build).
- Тестове: `Tests/EditMode/*.cs`; пускат се от `Window > General > Test Runner > EditMode`.
- Build: `Editor/BuildScript.cs`. Поддържан път е менюто **GlassGuide > Build Android APK**, не Gradle директно.

---

## 5. Важни assembly граници

Има четири asmdef-а:

| Assembly | Къде | Може да референцира |
|---|---|---|
| `GlassGuide.UI` | `UI/` | uGUI, UIElements, TextMeshPro, `UnityUIToolkitExtensions` |
| `GlassGuide.Runtime` | `Runtime/` | `GlassGuide.UI`, Input System, XREAL и др. |
| `GlassGuide.Editor` | `Editor/` | `GlassGuide.Runtime`, само платформа Editor |
| `GlassGuide.Tests.EditMode` | `Tests/EditMode/` | Runtime, само Editor |

Практическо правило:

- В `UI/` **не слагай** `using GlassGuide;` и не викай `Bootstrap`, `GpsService`, `PoiService` директно. Ако ти трябва данни, добави го в `UiState` (`UiContract.cs`) и го попълни в Presenter-а.
- В `Runtime/` можеш да използваш UI contract-а и да композираш гледките.
- В `Editor/` пиши само editor инструменти, менюта и build логика. Ако файл в `Runtime/` е editor-only, дръж го под `#if UNITY_EDITOR`.

---

## 6. Отваряне във Visual Studio Community

1. Инсталирай Unity `6000.6.11f1` с Android модул и Visual Studio Community с workload **Game development with Unity**.
2. Отвори папката на проекта като Unity проект (не като обикновена VS папка). Изчакай импорта да завърши.
3. В Unity: `File > Open C# Project`. Ако няма `.sln`, отвори някой `.cs` с двоен клик — Unity ще генерира `GlassGuide.sln` и `.csproj` файлове.
4. Отвори генерирания `.sln` във Visual Studio Community. Не редактирай ръчно `.csproj` файловете — те се прегенерират от Unity.
5. Редактирай `.cs`, `.uxml`, `.uss` и `.shader` под `Assets/GlassGuide/`. За UXML/USS можеш и text editor, и UI Builder.
6. Save във VS → върни се в Unity → Unity автоматично прекомпилира. Грешките се виждат в **Console**, не само в VS.
7. За преглед: `Window > General > Test Runner > EditMode` за тестове; `GlassGuide > Glasses Preview` за HUD; `Play` за телефонния UI.

Ако преместваш/преименуваш файл, прави го от Unity Project прозореца, за да се премести и неговият `.meta`.

---

## 7. Бързи проверки преди да кажеш “готово”

- `Console`: няма `error CS`, `Shader error`, `Script error`.
- В `Play`: Places връща реални Wikipedia резултати с ненулеви разстояния; изборът сменя `Destination`/`Distance`.
- В `GlassGuide > Glasses Preview`: има background/gradient, comfort рамка, голям горен ляв блок, долна стрелка, миникарта, information line, quality chip, 1x/2x и симулаторът е явно означен като editor-only.
- В GLASSES режим телефонната гледка не е изтрита; Commands от телефона обновяват HUD-а.
- Не си пипал `Packages/`, `Assets/Samples/`, `Library/`, `Temp/`, `Logs/`, `.meta`, `BuildInfo.cs`.
- Нищо не е проверявано на реални XREAL очила в този проект; твърденията са за код и Editor поведение.
