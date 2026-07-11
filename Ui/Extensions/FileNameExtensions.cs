using Ui.Events;

namespace Ui.Extensions
{
    public static class FileNameExtensions
    {
        public static void SetLastPath(string textBlockName, List<string> pathList)
        {
            var fileName = GetCleanFileName(pathList);
            switch (pathList.Count)
            {
                case 0:
                    UpdateTextBlockEvents.UpdateText(textBlockName, string.Empty);
                    break;
                case 1:
                    UpdateTextBlockEvents.UpdateText(textBlockName, fileName);
                    break;
                default:
                    var normalizedFileName = $"[+ {pathList.Count - 1}] {fileName}";
                    UpdateTextBlockEvents.UpdateText(textBlockName, normalizedFileName);
                    break;
            }
        }

        private static string? GetCleanFileName(List<string> pathList) =>
            Path.GetFileNameWithoutExtension(pathList.LastOrDefault());
    }
}
