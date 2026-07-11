using Business.Extensions;
using Business.Services.Interfaces;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;

namespace Business.Services.Excel
{
    public class ExcelService(IDialogService dialogService) : IExcelService
    {
        public async Task ShowFileDetails(IExcelFile file)
        {
            IList<IExcelSheet> pages = [.. file.SheetList];

            for (var page = 0; page < pages.Count; page++)
            {
                var response = ShowPageDetails(pages[page]);

                var showNext = await dialogService.OkCancelDialogAsync(
                    file.FileName,
                    $"{file.FileName} ({file.ShopName}) {page + 1}/{pages.Count}\n{response}"
                );
                if (showNext)
                    continue;

                return;
            }
        }

        public string ShowPageDetails(IExcelSheet sheet)
        {
            string response;
            if (!sheet.MappedHeaders.IsNullOrEmpty())
                response =
                    $"{sheet.SheetName}\n\n{string.Join("\n", sheet.MappedHeaders.Select(kv => $"{kv.Key}: {kv.Value}"))}";
            else
                response = $"{sheet.SheetName}\n\nHeaders is null.";
            return response;
        }
    }
}
