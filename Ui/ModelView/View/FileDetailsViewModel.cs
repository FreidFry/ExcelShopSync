using Business.Services.Excel;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using OfficeOpenXml;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.ModelView.Base;
using Ui.ModelView.Models.PriceLists;

namespace Ui.ModelView.View
{
    /// <summary>Сведения о выбранном файле: магазин, листы и то, как программа поняла их колонки.</summary>
    public partial class FileDetailsViewModel : ViewModelBase
    {
        private const string Resource = "FileDetailsWindow";
        private const string ShopResource = "ShopManagerWindow";

        // Логическая колонка → подпись из окна шаблонов, чтобы одно и то же называлось одинаково.
        private static readonly (string Column, string LabelKey)[] MainColumns =
        [
            (ConstColumn.Article, "Article"),
            (ConstColumn.Price, "Price"),
            (ConstColumn.PriceOld, "OldPrice"),
            (ConstColumn.Availability, "Availability"),
            (ConstColumn.Quantity, "Quantity"),
            (ConstColumn.Discount, "Discount"),
            (ConstColumn.DiscountFrom, "DiscountStart"),
            (ConstColumn.DiscountTo, "DiscountEnd"),
        ];

        private readonly ILocalizationService _localization;
        private readonly Func<FileDetails, Task<FileDetails?>> _openTemplate;

        private FileDetails _details;

        /// <param name="openTemplate">Открыть шаблон магазина; возвращает перечитанный файл или <c>null</c>.</param>
        public FileDetailsViewModel(
            FileDetails details,
            ILocalizationService localization,
            Func<FileDetails, Task<FileDetails?>> openTemplate,
            PriceListMarkupViewModel markup
        )
        {
            _details = details;
            _localization = localization;
            _openTemplate = openTemplate;
            Markup = markup;
            markup.MarksChanged += RaiseColumnsChanged;
            Apply(details);
        }

        /// <summary>Колонка артикула выбранного листа не узнана и не отмечена.</summary>
        public bool IsArticleMissing => SelectedSheet is { IsArticleMissing: true } sheet && !Markup.IsMarked(sheet.Name);

        /// <summary>
        /// Откуда взялись колонки листа: найденное по заголовкам выглядит как готовая разметка, хотя это догадка.
        /// <c>null</c> — пояснять нечего.
        /// </summary>
        public string? ColumnsHint =>
            SelectedSheet is not { IsEmpty: false } sheet ? null
            : Markup.IsMarked(sheet.Name) ? L("ColumnsMarked")
            : HasShop || sheet.IsArticleMissing ? null
            : L("ColumnsAuto");

        public PriceListMarkupViewModel Markup { get; }

        /// <summary>Файл узнанного магазина читается по его шаблону — размечать нечего.</summary>
        public bool CanMark => !HasShop || Markup.HasSaved;

        public string FileName => _details.FileName;
        public string FilePath => _details.Path;
        public bool HasShop => _details.ShopName is not null;

        public string ShopText =>
            _details.ShopName is { } shop ? string.Format(L("Shop"), shop)
            : _details.ShopCandidates.Count > 0 ? string.Format(L("ShopAmbiguous"), string.Join(", ", _details.ShopCandidates))
            : L("ShopUnknown");

        public string TemplateText => L(HasShop ? "OpenTemplate" : "CreateTemplate");
        public string DataHint => string.Format(L("DataHint"), FileDetailsReader.PreviewRows);

        /// <summary>Лист показан не до конца, а разметка действует и ниже. <c>null</c> — показан весь.</summary>
        public string? DataCutHint =>
            SelectedSheet is { IsCut: true } ? string.Format(L("DataCut"), FileDetailsReader.PreviewRows) : null;

        [Reactive]
        public partial IReadOnlyList<SheetView> Sheets { get; private set; } = [];

        private SheetView? _selectedSheet;

        public SheetView? SelectedSheet
        {
            get => _selectedSheet;
            set
            {
                // Сначала разметка: окно по смене листа сразу рисует его ячейки.
                Markup.SelectSheet(value?.Name);
                this.RaiseAndSetIfChanged(ref _selectedSheet, value);
                this.RaisePropertyChanged(nameof(DataCutHint));
                RaiseColumnsChanged();
            }
        }

        private void RaiseColumnsChanged()
        {
            this.RaisePropertyChanged(nameof(IsArticleMissing));
            this.RaisePropertyChanged(nameof(ColumnsHint));
        }

        [ReactiveCommand]
        private async Task OpenTemplateAsync()
        {
            if (await _openTemplate(_details) is { } details)
                Apply(details);
        }

        private void Apply(FileDetails details)
        {
            var selected = SelectedSheet?.Name;
            _details = details;
            this.RaisePropertyChanged(nameof(HasShop));
            this.RaisePropertyChanged(nameof(CanMark));
            this.RaisePropertyChanged(nameof(ShopText));
            this.RaisePropertyChanged(nameof(TemplateText));

            Sheets = [.. details.Sheets.Select(Describe)];
            SelectedSheet = Sheets.FirstOrDefault(s => s.Name == selected) ?? Sheets.FirstOrDefault();
        }

        private SheetView Describe(SheetDetails sheet)
        {
            var labels = MainColumns
                .Select(c => (c.Column, Label: _localization.GetString(ShopResource, c.LabelKey)))
                .ToList();

            List<RecognizedColumn> recognized = [];
            foreach (var (column, label) in labels)
            {
                // В прайс-листе на строке бывает несколько товаров, и у каждого своя колонка артикула.
                var found = sheet.Columns.Where(c => c.LogicalColumn == column).ToList();
                if (found.Count == 0)
                    recognized.Add(new RecognizedColumn(label, null, null, null));
                foreach (var details in found)
                {
                    var sample = sheet
                        .Cells.Skip(details.HeaderRow)
                        // В просмотр попадают только первые колонки, а найденная может быть и дальше.
                        .Select(r => r.ElementAtOrDefault(details.Number - 1) ?? string.Empty)
                        .FirstOrDefault(v => v.Length > 0);
                    recognized.Add(new RecognizedColumn(label, details.Header, details.Letter, sample));
                }
            }

            var isEmpty = sheet.Columns.Count == 0;
            return new SheetView(
                sheet.Name,
                isEmpty ? L("SheetEmpty") : string.Format(L("SheetSummary"), sheet.RowCount, sheet.Columns.DistinctBy(c => c.Number).Count()),
                isEmpty,
                sheet.Columns.All(c => c.LogicalColumn != ConstColumn.Article),
                recognized,
                [.. sheet.Columns.Where(c => c.LogicalColumn is null).Select(c => c.Header)],
                [
                    .. Enumerable
                        .Range(1, sheet.Cells.Count == 0 ? 0 : sheet.Cells[0].Count)
                        .Select(number => new PreviewColumn(
                            ExcelCellAddress.GetColumnLetter(number),
                            labels.Find(l => sheet.Columns.Any(c => c.Number == number && c.LogicalColumn == l.Column)).Label
                        )),
                ],
                [.. sheet.Cells.Select((cells, i) => new GridRow(i + 1, cells))],
                sheet.Merges,
                sheet.IsCut
            );
        }

        private string L(string key) => _localization.GetString(Resource, key);
    }
}
