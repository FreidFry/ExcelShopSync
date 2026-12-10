using Business.Services.Excel;
using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.ModelView.Base;

namespace Ui.ModelView.View
{
    /// <summary>Строка «значение → колонка файла». <c>Header == null</c> — колонка не найдена.</summary>
    public record RecognizedColumn(string Label, string? Header, string? Letter, string? Sample)
    {
        public bool IsFound => Header is not null;
    }

    /// <summary>Колонка таблицы с данными; <c>Label</c> — чем её считает программа.</summary>
    public record PreviewColumn(string Header, string? Label);

    public record SheetView(
        string Name,
        string Summary,
        bool IsEmpty,
        bool IsArticleMissing,
        IReadOnlyList<RecognizedColumn> Recognized,
        IReadOnlyList<string> Others,
        IReadOnlyList<PreviewColumn> Columns,
        IReadOnlyList<List<string>> Rows
    )
    {
        public bool HasOthers => Others.Count > 0;
    }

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

        // Комплекты есть только в прайс-листах, поэтому «не найдена» о них не пишем.
        private static readonly (string Column, string LabelKey)[] ComplectColumns =
        [
            (ConstColumn.ComplectArticle, "Article"),
            (ConstColumn.ComplectPrice, "Price"),
            (ConstColumn.ComplectAvailability, "Availability"),
            (ConstColumn.ComplectQuantity, "Quantity"),
        ];

        private readonly ILocalizationService _localization;
        private readonly Func<FileDetails, Task<FileDetails?>> _openTemplate;

        private FileDetails _details;

        /// <param name="openTemplate">Открыть шаблон магазина; возвращает перечитанный файл или <c>null</c>.</param>
        public FileDetailsViewModel(
            FileDetails details,
            ILocalizationService localization,
            Func<FileDetails, Task<FileDetails?>> openTemplate
        )
        {
            _details = details;
            _localization = localization;
            _openTemplate = openTemplate;
            Apply(details);
        }

        public string FileName => _details.FileName;
        public string FilePath => _details.Path;
        public bool HasShop => _details.ShopName is not null;

        public string ShopText =>
            _details.ShopName is { } shop ? string.Format(L("Shop"), shop) : L("ShopUnknown");

        public string TemplateText => L(HasShop ? "OpenTemplate" : "CreateTemplate");
        public string DataHint => string.Format(L("DataHint"), FileDetailsReader.PreviewRows);

        [Reactive]
        public partial IReadOnlyList<SheetView> Sheets { get; private set; } = [];

        [Reactive]
        public partial SheetView? SelectedSheet { get; set; }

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
            this.RaisePropertyChanged(nameof(ShopText));
            this.RaisePropertyChanged(nameof(TemplateText));

            Sheets = [.. details.Sheets.Select(Describe)];
            SelectedSheet = Sheets.FirstOrDefault(s => s.Name == selected) ?? Sheets.FirstOrDefault();
        }

        private SheetView Describe(SheetDetails sheet)
        {
            var labels = MainColumns
                .Select(c => (c.Column, Label: _localization.GetString(ShopResource, c.LabelKey), IsMain: true))
                .Concat(
                    ComplectColumns.Select(c =>
                        (
                            c.Column,
                            Label: string.Format(L("Complect"), _localization.GetString(ShopResource, c.LabelKey)),
                            IsMain: false
                        )
                    )
                )
                .ToList();

            List<RecognizedColumn> recognized = [];
            foreach (var (column, label, isMain) in labels)
            {
                var index = sheet.Columns.ToList().FindIndex(c => c.LogicalColumn == column);
                if (index < 0)
                {
                    if (isMain)
                        recognized.Add(new RecognizedColumn(label, null, null, null));
                    continue;
                }
                var sample = sheet.Preview.Select(r => r[index]).FirstOrDefault(v => v.Length > 0);
                var found = sheet.Columns[index];
                recognized.Add(new RecognizedColumn(label, found.Header, found.Letter, sample));
            }

            var isEmpty = sheet.Columns.Count == 0;
            return new SheetView(
                sheet.Name,
                isEmpty ? L("SheetEmpty") : string.Format(L("SheetSummary"), sheet.RowCount, sheet.Columns.Count),
                isEmpty,
                sheet.Columns.All(c => c.LogicalColumn != ConstColumn.Article),
                recognized,
                [.. sheet.Columns.Where(c => c.LogicalColumn is null).Select(c => c.Header)],
                [
                    .. sheet.Columns.Select(c => new PreviewColumn(
                        c.Header,
                        labels.FirstOrDefault(l => l.Column == c.LogicalColumn).Label
                    )),
                ],
                sheet.Preview
            );
        }

        private string L(string key) => _localization.GetString(Resource, key);
    }
}
