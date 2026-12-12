using System.Text.Json;
using System.Text.RegularExpressions;
using Business.Extensions;
using Core.Entity;
using Core.Helpers;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;

namespace Business.Services.PriceLists
{
    /// <summary>Разметки прайс-листов пользователя: хранение в price-list-layouts.json и поиск подходящей файлу.</summary>
    public partial class PriceListLayouts(IAppPathsProvider paths, ILogger logger)
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        private readonly Lock _sync = new();
        private List<PriceListLayout>? _layouts;

        private string FilePath => Path.Combine(paths.AppStorageRootPath, "price-list-layouts.json");

        [GeneratedRegex(@"[^\p{L}]+")]
        private static partial Regex NotLetters();

        /// <returns><c>null</c> — разметки для файла нет, он читается по заголовкам.</returns>
        public PriceListMatch? Find(IExcelFile file)
        {
            List<PriceListLayout> layouts;
            lock (_sync)
                layouts = [.. Load()];
            if (layouts.Count == 0)
                return null;

            var key = FileKey(file.FileName);
            var grids = file.SheetList.Select(s => s.ToGrid()).ToList();
            List<PriceListLayout> own = [];
            List<PriceListLayout> others = [];
            // Чужая разметка не отменяет ни узнанный магазин, ни выбор из нескольких подошедших: иначе файл
            // читался бы как прайс-лист, без шаблона и связей, и товары оказались бы «отсутствующими».
            var isShop = !string.IsNullOrEmpty(file.ShopName) || file.ShopCandidates.Count > 0;
            foreach (var layout in layouts)
            {
                // Без шапок чужую разметку от своей не отличить: имена листов у всех «Лист1».
                var isOwn = layout.FileKey == key;
                if (!isOwn && (isShop || layout.Sheets.All(s => s.Blocks.All(b => b.Header.Count == 0))))
                    continue;
                if (Locate(layout, grids) is { } located)
                    (isOwn ? own : others).Add(located);
            }

            if (own.Count > 0)
                return new PriceListMatch(own[^1], false);
            if (others.Count > 0)
                // Подошло несколько чужих — какая верна, неизвестно.
                return new PriceListMatch(others[^1], others.Count > 1);

            // Файл узнанного магазина читается по его шаблону, совпадение одного имени этого не меняет.
            var saved = layouts.LastOrDefault(l => l.FileKey == key);
            return saved == null || !string.IsNullOrEmpty(file.ShopName) ? null : new PriceListMatch(saved, true);
        }

        /// <summary>Находит разметку открытого источника и записывает её в файл.</summary>
        public void Apply(IExcelFile file)
        {
            file.PriceList = Find(file);
            if (file.PriceList == null)
                return;
            // Пользователь разметил файл как прайс-лист — магазин у него уже не спрашиваем.
            file.ShopName = string.Empty;
            file.ShopCandidates = [];
        }

        /// <summary>Сохраняет разметку; с тем же Id — заменяет прежнюю.</summary>
        public void Save(string fileName, PriceListLayout layout, IReadOnlyCollection<SheetGrid> grids)
        {
            layout.FileKey = FileKey(fileName);
            foreach (var sheet in layout.Sheets)
                if (grids.FirstOrDefault(g => g.Name == sheet.Sheet) is { } grid)
                    LayoutLocator.Remember(sheet, grid);

            lock (_sync)
            {
                List<PriceListLayout> layouts = [.. Load().Where(l => l.Id != layout.Id), layout];
                Write(layouts);
            }
        }

        public void Remove(Guid id)
        {
            lock (_sync)
                Write([.. Load().Where(l => l.Id != id)]);
        }

        /// <summary>Убирает разметку одного листа; остальные листы остаются размеченными.</summary>
        /// <returns><c>false</c> — размеченных листов не осталось, разметка удалена целиком.</returns>
        public bool RemoveSheet(Guid id, string sheet)
        {
            lock (_sync)
            {
                var layouts = Load();
                if (layouts.Find(l => l.Id == id) is not { } layout)
                    return false;
                var rest = new PriceListLayout
                {
                    Id = layout.Id,
                    FileKey = layout.FileKey,
                    Sheets = [.. layout.Sheets.Where(s => s.Sheet != sheet)],
                };
                Write([.. layouts.Select(l => l.Id == id ? rest : l).Where(l => l.Sheets.Count > 0)]);
                return rest.Sheets.Count > 0;
            }
        }

        private static PriceListLayout? Locate(PriceListLayout layout, List<SheetGrid> grids)
        {
            var located = new PriceListLayout { Id = layout.Id, FileKey = layout.FileKey };
            foreach (var sheet in layout.Sheets)
            {
                var grid = grids.Find(g => g.Name == sheet.Sheet);
                if (grid == null || LayoutLocator.Locate(sheet, grid) is not { } found)
                    return null;
                located.Sheets.Add(found);
            }
            return located;
        }

        private static string FileKey(string fileName)
        {
            var name = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
            var letters = NotLetters().Replace(name, " ").Trim();
            return letters.Length > 0 ? letters : name;
        }

        private List<PriceListLayout> Load()
        {
            if (_layouts != null)
                return _layouts;
            try
            {
                _layouts = File.Exists(FilePath)
                    ? JsonSerializer.Deserialize<List<PriceListLayout>>(File.ReadAllText(FilePath), JsonOptions) ?? []
                    : [];
            }
            catch (JsonException ex)
            {
                // Испорченный файл не мешает работе: прайс-листы читаются по заголовкам, как без разметки.
                // Прежний файл откладываем: иначе первая же новая разметка затёрла бы все остальные.
                logger.LogError($"Price list layouts not loaded: {ex.Message}");
                SafeFile.SetAside(FilePath);
                _layouts = [];
            }
            return _layouts;
        }

        private void Write(List<PriceListLayout> layouts)
        {
            Directory.CreateDirectory(paths.AppStorageRootPath);
            SafeFile.WriteAllText(FilePath, JsonSerializer.Serialize(layouts, JsonOptions));
            _layouts = layouts;
        }
    }
}
