using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Persistence.Model
{
    /// <summary>
    /// Concrete implementation of <see cref="IExcelFile"/> backed by EPPlus.
    /// </summary>
    public class ExcelFile : IExcelFile
    {
        private readonly IDialogService _dialogService;
        /// <inheritdoc />
        public string FileLocation { get; set; }
        /// <inheritdoc />
        public string FileName { get; set; }
        /// <inheritdoc />
        public string? ShopName { get; set; }
        // ReSharper disable once UnusedAutoPropertyAccessor.Global
        public string? Language { get; set; }
        /// <inheritdoc />
        public ExcelPackage ExcelPackage { get; set; }
        /// <inheritdoc />
        public List<IExcelSheet>? SheetList { get; set; }

        public ExcelFile(IDialogService dialogService, string path)
        {
            _dialogService = dialogService;
            FileLocation = path;
            FileName = Path.GetFileName(path);
            ExcelPackage = new ExcelPackage(path);
        }

        /// <inheritdoc />
        public async Task ShowFileDetails()
        {
            for (var page = 0; page < (SheetList?.Count ?? 0); page++)
            {
                var response = SheetList![page].ShowPageDetails();
                var showNext = await _dialogService.OkCancelDialogAsync(
                    FileName,
                    $"{FileName} ({ShopName}) {page + 1}/{SheetList.Count}\n{response}");
                if (showNext) continue;

                return;
            }
        }
    }
}
