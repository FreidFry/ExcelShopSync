# ExcelShopSync (ESS)

Десктопное приложение (Avalonia 12, .NET 10) для синхронизации Excel-файлов магазинов и маркетплейсов
по артикулам: перенос цен, наличия, количества, скидок и дат скидок из прайс-листов/других магазинов,
наценка в процентах, поиск отсутствующих артикулов. Продукт: «Excel Shop Synchronizer», компания F4Labs.
Пользовательская документация — `README.md` (+ `README_ru.md`, `README_ua.md`, держать все три в синхроне).
Контракт поведения — `BEHAVIOR.md`: правила операций, границы, инварианты и известные ограничения. Читать перед изменением
логики и обновлять вместе с ней.

## Команды

```powershell
dotnet build ExcelShopSync.sln
dotnet test Tests/Tests.csproj
dotnet run --project Ui/Ui.csproj
```

- Тесты: xunit v3 (`Tests` — `OutputType=Exe`, так нужно для v3). CI (`.github/workflows/Build.yml`) на каждый PR и
  push в `main` гоняет тесты на ubuntu и windows и проверяет publish win-x64/linux-x64; релиз — только по тегу `v*.*.*`,
  и тег должен совпадать с `Version`. Ручной запуск собирает архивы и установщик без релиза.
- Обновление: CI подписывает `SHA256SUMS.txt` ключом ECDSA P-256 из секрета `UPDATE_SIGNING_KEY` (`SHA256SUMS.txt.sig`);
  приложение проверяет подпись открытым ключом `Ui/Assets/update-signing.pub.pem` (`UpdateVerifier`) и без неё не обновляется.
- Установщик Windows — `Setup/installer.iss` (Inno Setup), собирается в CI из того же архива. Только первая установка, обновляет
  по-прежнему `Updater`. `AppId` менять нельзя; он же — в `InstalledAppEntry` (версия в списке приложений Windows).
  Список файлов для обновления и удаления — общий `.update-manifest`.
- Версия задаётся в одном месте — `Directory.Build.props` (`Version`/`AssemblyVersion`/`FileVersion`), CI берёт её оттуда.
- `LICENSE` и `THIRD-PARTY-NOTICES.txt` попадают в архив релиза рядом с exe. Добавили или убрали пакет — обновить список в
  `THIRD-PARTY-NOTICES.txt`; лицензия пакета должна быть совместима с GPL-3.0 (MediatR 13+ и EPPlus 5+ — нет).
- В Debug определена константа `DESIGNER`.

## Проекты

| Проект | Назначение |
|---|---|
| `Core` | Интерфейсы, сущности (`Product`, `ShopTemplate`, `ExcelFile/Sheet`), константы колонок (`ConstColumn`, `ConstAvailability`), `ProductProcessingOptions`, `AppPathsProvider`, описания операций (`OperationInfo`, `OperationCatalog`). Без бизнес-логики. |
| `Business` | Операции синхронизации, работа с Excel (EPPlus 4.5.3.3), хранилища, фабрики, отчёт о запуске. |
| `LocalDataBaseModule` | База сопоставлений артикулов («связи»), EF Core + SQLite: `LinksDatabase` (файл базы), `DatabaseSearcher` (поиск), `ProductLinkStore` (чтение и правка), `LegacyLinksImporter` (перенос из прежних версий). Без UI. |
| `Localization` | `.resx` (en / ru / uk) + `LocalizationService` (`GetString(file, key)`, `GetErrorString`, `GetMessageString`). |
| `Ui` | Avalonia-приложение (сборка `ExcelShopSyncronizer`: это имя и в `avares://…`, прежние версии запускают его после обновления; точка входа, MVVM, окна, контролы, DI-регистрация, `ConfigManager`, `SessionStateStore`). |
| `Setup` | Отдельный exe `Updater` (без UI, trimmed) — обновлятор; копируется рядом с `Ui` при publish (таргет `CopyUpdater`). `UpdateInstaller` ставит архив с откатом и удаляет устаревшие файлы по манифесту `.update-manifest`. |
| `WPFAboutF4Labs` | Окно «О программе» (несмотря на имя — Avalonia). |
| `Tests` | Юнит- и end-to-end тесты; ссылается на `Ui`, поэтому видит всё. |

Зависимости: `Core` ← `Localization`, `Business`, `LocalDataBaseModule` ← `Ui` ← `Tests`.

## Архитектура и ключевые потоки

- **DI**: всё регистрируется в `Ui/AppConfigs/DependencyInjection.cs` + `Business/Extensions/DependencyCollentions.cs`.
  В тестах — **отдельная копия** регистрации `Tests/TestServicesDI.cs`: при добавлении сервиса обновлять обе.
  Исключения — операции (`AddOperations()`) и база связей (`AddProductLinks()`): они одни на всех.
- **Старт** (`Ui/App.axaml.cs`): строится ServiceProvider, применяются язык/тема из настроек; hosted-сервисы
  (`ShopStorageHostedService` — загрузка шаблонов магазинов) и инициализация БД запускаются асинхронно после
  открытия главного окна.
- **Настройки**: `ConfigManager` — единственный владелец `IAppSettings` (`settings.json`). Пути — `AppPathsProvider`:
  данные пользователя в `%USERPROFILE%/F4Labs/ExcelShopSyncronizer/` (`Shops/`, `settings.json`).
  Состояние сессии (выбранные задачи, наценка, файлы) — `SessionStateStore`.
- **Операции** (`Business/Services/Sync*.cs`, `IncreasePricePercent`, `RoundPrices`, `FindMissingProducts`, `ZeroMissingStock`):
  реализуют `ISyncOperation`, описание `OperationInfo` — в статическом свойстве `Info` класса, регистрация — в
  `AddOperations` (`DependencyCollentions`). По файлам сами не ходят: `OpenSheet` готовит обработчик строки, строки подаёт пайплайн.
  Порядок выполнения считает `OperationGraph` по зависимостям из `Info`: `DependsOn` (обязательная), `RunAfter`/`RunBefore`
  (если такая операция есть), где их нет — порядок регистрации. Граф строится один раз по всем операциям (`OperationCatalog`),
  выбранные берутся из него. Порядок строк в `AddOperations` — порядок в окне; если операции важно место, объявлять зависимость, а не полагаться на него. `SavePackages` — не задача: всегда последний и выполняется отдельно.
  `SkipWhen` — операция пропускается, если запускается любая из перечисленных (она делает ту же работу); считает это
  `OperationGraph.RemoveSkipped`, порядок от `SkipWhen` не зависит.
  Имена операций (`OperationIds`) менять нельзя: под ними выбор хранится в `session.json`.
- **Список задач** (`Ui/ModelView/Models/Tasks`): `TaskList` строит строки окна по `OperationCatalog` и передаёт выбор
  в `ProductProcessingOptions` (`IsSelected`/`SetSelected`). Подпункты: параметр-флажок — `OperationInfo.Options`,
  операция-подпункт — `ParentIds` (несколько задач — один общий флажок, как у округления), сложная настройка (процент наценки) — `ITaskEditor` + DataTemplate в `MainWindow`.
- **Запуск** (`Business/Factories/OperationTaskFactory.cs`): новый DI-scope на каждый запуск →
  `ITaskPipeline.Prepare` (товары из источников) → `ITaskPipeline.Process` (один проход, в конце —
  `ISyncOperation.AfterPass`) → предпросмотр (`IRunPreviewService`, пользователь может отменить сохранение) →
  `ISyncOperation.BeforeSave` (подсветка отсутствующих) → сохранение (в UI-потоке, т.к. там диалоги) → запись отчёта
  `.xlsx` рядом с файлом.
- **Пайплайн** (`Business/Pipeline`): на каждой строке — значения «до» → все задачи → отчёт (`RunReportBuilder`); о конкретных
  задачах ни он, ни фабрика не знают. Строки, связанные вертикальным объединением, идут одной группой
  (`SheetContext.GetRowGroups`): задача проходит всю группу, потом следующая задача. Иначе наценка первой строки изменила бы
  общую цену раньше, чем перенос дойдёт до второй.
- **Замеры времени**: строки `TIME` в журнале. Этап целиком — `using (logger.MeasureTime("..."))`; время задач на строках копит
  `RunTimings` (пайплайн сам, в задачах ничего писать не нужно): вложенный замер вычитается из внешнего.
- **Вопросы по ходу запуска**: `RunQuestions` в конструкторе задачи. `Ask` возвращает значение выбранного варианта прямо в код
  задачи, `Confirm` — «Продолжить / Отмена»; «Отмена» прерывает запуск (`RunCancelledException`). `RepeatKey` добавляет «Применить
  ко всем» до конца запуска. Спрашивать только в фоновом потоке (`Start`, `OpenSheet`, обработчик строки, `AfterPass`), не в
  `BeforeSave`. Если от ответа зависят значения — до записи в ячейку: в `AfterPass` отчёт о строках уже собран.
  В тестах отвечает `TestQuestionDialog`.
- **Отмена/прогресс**: `RunContext` (AsyncLocal). Строки перебирают через `ExcelPageExtensions.GetFullRowRange*` —
  там же проверка отмены и отчёт о строках. Операциям об этом думать не нужно, это делает пайплайн.
- **Ошибки в операциях**: локализованные строки в `Errors`. Исключение задачи ловит пайплайн: она снимается с листа,
  остальные продолжают. `OperationCanceledException` всегда пробрасывать.
- **Поиск товара**: `RowContext.Product` — один раз на строку для всех задач: артикул из целевого файла →
  `IDatabaseSearcher.SearchProduct(shopName, article)` (учёт связей из БД) → `IProductStorage.FindProduct`. Совпадение артикулов строгое (кириллица/латиница различаются).
- **База связей** (`Products.db`): таблицы `Products`, `Shops`, `ShopArticles`. Контекст — новый на каждое действие
  (`LinksDatabase.CreateContext`), делить его между потоками нельзя. Запросы — только через EF (LINQ), без SQL в коде.
  Сущности (`LinkedProduct`, `LinkedShop`, `ShopArticle`) — в `Core/Entity`, без атрибутов EF; ключи и индексы — в
  `LocalDataBaseModule/Persistance/Configurations` (у каждой базы конфигурация своя).
  После изменения сущностей или конфигурации нужна миграция (`dotnet ef migrations add Имя --project LocalDataBaseModule
  --context LinksDbContext`), на старте применяет `DbCreateManager`. EF Core держать на версии, подходящей к
  `TargetFramework` (EF 11 требует .NET 11). База прежних версий (таблица `ProductShopMapping`, колонка на магазин) при
  запуске заменяется новой с теми же связями, старая остаётся рядом как `Products.old-*.db`; читает её `Legacy`.
- **Шаблоны магазинов** (`ShopTemplate`): сопоставление колонок магазина с логическими (`Article`, `Price`, ...),
  карта наличия, формат даты. Имя нормализуется: пробелы → `_`, upper-case.
- **Разметка прайс-листов** (`Business/Services/PriceLists`): пользователь отмечает колонки кликами в «Сведениях о файле»
  (`PriceListMarkupViewModel`, `SheetMarkup`). Лист делится на блоки (`LayoutBlock`), блок — на пары «артикул + значения»
  (`ColumnPair`); хранит `PriceListLayouts` в `price-list-layouts.json`. Место блоков в новом файле ищет `LayoutLocator`,
  при сдвиге — `PriceListMatch.NeedsCheck`, запуск прерывается. Подошедшая разметка — `IExcelFile.PriceList`.
- **Предупреждения** (`RunReport.Warnings`, вкладка «Внимание»): странности, которые не мешают сохранению; тот же `SkippedRow` и `SkipReason`.
  Новую причину добавлять и в `RunPreviewWindow`, и в `RunReportWriter`.
- **Файлы данных пользователя** писать через `SafeFile.WriteAllText`, нечитаемые откладывать `SafeFile.SetAside`.
- **Запись в ячейки** — только `page.WriteCell`, цены — `page.WritePrice` (помнит точную цену: её берут наценка и округление), скидки — `page.WriteDiscount`, даты — `page.WriteDate`, статусы — `page.WriteStatus` (`IExcelSheet`): красит изменённое и не пишет в скрытые объединением ячейки.
- Наценка: `ProductProcessingOptions.TryGetPriceMultiplier` (<100 — процент наценки, ≥100 — процент от цены;
  >200 требует подтверждения).

## Добавление новой операции

1. Класс в `Business/Services`, реализующий `ISyncOperation`: обязательны `Errors` и `OpenSheet`. Описание —
   `public static OperationInfo Info`: `SourceColumns` — что читать из источников, `Columns` — без каких колонок файла
   сообщить об ошибке, `NeedsSource = false` — источники не нужны, `RunAfter`/`RunBefore`/`DependsOn` — место среди
   других операций (по `Id`; встроенные о новой не знают), `SkipWhen` — вместе с какими не нужна.
2. `services.AddOperation<Xxx>(Xxx.Info)` в `AddOperations` или в регистрации своего модуля — строка в окне
   появится сама. Пайплайн, фабрику запуска и отчёт править не нужно.
3. Строки локализации в 3 языках (ключи — в `OperationInfo`).
4. Только если нужно поле, которого ещё нет в `Product`, — его чтение в `MarketProductImporter`/`FetchProductPriceList`
   и строка в `Product.HasValue`.
5. Тест (см. `Tests/Factories/ProcessingOrderTest.cs`, `Tests/EndToEnd/OperationsEndToEndTest.cs`).

## Соглашения

- Комментарии в коде — на русском, объясняют «почему». Сообщения коммитов — на английском, в повелительном наклонении
  (`Fix ...`, `Add ...`, `Move ...`), одна строка-заголовок.
- Один файл — один тип, имя файла совпадает с именем типа (у сущностей — всегда). Исключения: вложенные закрытые типы
  и пары «интерфейс и его обобщённый вариант».
- Primary constructors используются для сервисов, но IDE0290 отключён — не навязывать их.
- `Nullable` включён глобально; `ImplicitUsings` включены.
- Любой текст для пользователя — только через `.resx` в трёх культурах: `""` (en), `ru-RU`, `uk-UA`.
  Файлы называть `*.ru-RU.resx` / `*.uk-UA.resx` во всех проектах: при разном регистре сборка на Linux падает
  (`ru-ru` и `ru-RU` там — разные папки).
- Язык программы — `Loc.Instance.Culture`, а не `CultureInfo.CurrentUICulture`: культура потока, изменённая в асинхронной
  команде, после неё откатывается.
- Avalonia: compiled bindings по умолчанию (`x:DataType` обязателен). Свойства UserControl'ов — обычные
  `StyledProperty` (`AvaloniaProperty.Register` + обёртка `GetValue`/`SetValue`), без генераторов.
  Темы/цвета в `Ui/Resources` подключены как `AvaloniaResource`, не `AvaloniaXaml`.
- ViewModel'и наследуют `ViewModelBase : ReactiveObject` (ReactiveUI, только в `Ui`). Простые свойства —
  `[Reactive] public partial T X { get; set; }` (ReactiveUI.SourceGenerators, класс `partial`); свойство с действием
  в сеттере или зависимыми свойствами — вручную через `this.RaiseAndSetIfChanged` / `this.RaisePropertyChanged`.
- Команды ViewModel'ей — `[ReactiveCommand]` на методе: `Xxx`/`XxxAsync` даёт свойство `XxxCommand`. Параметр команды
  строго типизирован: значение другого типа из XAML — исключение при клике, а `null` приходит как `default`.
  ReactiveUI настраивается в `Program` (`UseReactiveUI`), в тестах — в `Tests/ReactiveUiSetup.cs`. Необработанные
  ошибки команд ловит `App.HandleCommandError` (лог + диалог).
- `DataGrid` рисуется только со своей темой (подключена в `App.axaml`). Колонки с привязкой по индексу (`Cells[0]`)
  работают с `List<T>`, а не с `IReadOnlyList<T>` из выражения `[...]` — у того нет индексатора для привязки.
- HTML-гайды пользователя (`Ui/Web/*.html`, также в 3 языках) копируются в output и в релиз — папкой `Web` рядом с exe,
  а не внутрь него. Путь к странице — `GuideService.FindPage`.
- Excel-библиотека — EPPlus **4.5.3.3** (последняя LGPL-версия); не обновлять до 5+ (другая лицензия и API).
- Тестовые книги — `Tests/Files/*.xlsx` (CopyToOutputDirectory). E2E-тесты создают книги и базу связей
  во временной папке (`TempAppPaths`).
