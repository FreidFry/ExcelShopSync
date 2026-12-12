namespace Core.Interfaces
{
    public interface ILocalizationManager
    {
        /// <param name="code">Код культуры; пустой — язык системы.</param>
        void SetCulture(string code);
    }
}
