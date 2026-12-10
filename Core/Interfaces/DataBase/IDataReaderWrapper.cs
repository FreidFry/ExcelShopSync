using System.Data;

namespace Core.Interfaces.DataBase;

public interface IDataReaderWrapper : IDisposable
{
    bool Read();

    string GetString(int ordinal);

    IDataReader GetReader();

    new void Dispose();
}
