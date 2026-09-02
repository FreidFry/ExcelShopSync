namespace Core.Helpers
{
    public static class PathHelper
    {
        public static void CreateDirectory(params string[] pathSegments)
        {
            Directory.CreateDirectory(Path.Combine(pathSegments));
        }
    }
}
