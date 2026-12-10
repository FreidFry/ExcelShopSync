using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Core.Interfaces.DataBase;
using LocalDataBaseModule.Persistance;
using LocalDataBaseModule.Persistance.Models;
using Microsoft.Data.Sqlite;
using static LocalDataBaseModule.Extensions.DataGridCommands;

namespace LocalDataBaseModule.Extensions;

public class DataGridBuilder(ISqliteDbContext context)
{
    public void CreateDataGridColumns(
        DataGrid dataGrid,
        List<string> shopList,
        IDatabaseUpdateManager updateManager
    )
    {
        AddTextColumn(dataGrid, "Master", $"{Enums.MappingColumns.MasterArticle}");
        foreach (var colName in shopList)
        {
            AddTextColumn(dataGrid, colName, colName);
        }

        // Встроенное копирование берёт всю строку; своя команда копирует одну ячейку.
        dataGrid.ClipboardCopyMode = DataGridClipboardCopyMode.None;

        dataGrid.KeyBindings.AddRange(
            new List<KeyBinding>
            {
                new()
                {
                    Gesture = new KeyGesture(Key.C, KeyModifiers.Control),
                    Command = CopyCommand(dataGrid),
                },
                new()
                {
                    Gesture = new KeyGesture(Key.Delete),
                    Command = ClearCellCommand(dataGrid, updateManager),
                },
                new()
                {
                    Gesture = new KeyGesture(Key.Delete, KeyModifiers.Shift),
                    Command = RemoveProductCommand(dataGrid, context),
                },
            }
        );

        dataGrid.ContextMenu = CreateContextMenu(dataGrid, updateManager, context);
        dataGrid.CellEditEnded += (_, e) => CellEditEndedEvent(e, updateManager);
    }

    // Tag — имя колонки в БД: по нему команды и сохранение понимают, какую колонку менять.
    private static void AddTextColumn(DataGrid grid, string columnName, string columnNameInBd)
    {
        grid.Columns.Add(
            new DataGridTextColumn
            {
                Tag = columnNameInBd,
                Header = columnName,
                Binding = new Binding($"[{columnNameInBd}]") { Mode = BindingMode.TwoWay },
            }
        );
    }

    private static ContextMenu CreateContextMenu(
        DataGrid grid,
        IDatabaseUpdateManager updateManager,
        ISqliteDbContext context
    ) =>
        new()
        {
            ItemsSource = new[]
            {
                new MenuItem
                {
                    Header = "Copy",
                    Command = CopyCommand(grid),
                    InputGesture = new KeyGesture(Key.C, KeyModifiers.Control),
                },
                new MenuItem
                {
                    Header = "Clear Cell",
                    Command = ClearCellCommand(grid, updateManager),
                    InputGesture = new KeyGesture(Key.Delete),
                },
                new MenuItem
                {
                    Header = "Remove Product",
                    Command = RemoveProductCommand(grid, context),
                    InputGesture = new KeyGesture(Key.Delete, KeyModifiers.Shift),
                },
            },
        };

    /// <summary>
    /// Добавляет товар с временным основным артикулом <c>ProductN</c> (его потом переименовывают).
    /// Если такое имя уже занято, счётчик продолжается от последнего <c>Product*</c> в БД.
    /// </summary>
    public void AddNewProductRow(
        DataGrid dataGrid,
        ObservableCollection<DynamicRow> rows,
        ref int productCount
    )
    {
        try
        {
            var sql =
                $@"INSERT INTO ""{Enums.Tables.ProductShopMapping}"" (MasterArticle) VALUES ('Product{productCount++}');";
            context.ExecuteNonQuery(sql);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19) //Exist in the table
        {
            var existSql = $"""
                SELECT "{Enums.MappingColumns.MasterArticle}" FROM "{Enums.Tables.ProductShopMapping}"
                WHERE "{Enums.MappingColumns.MasterArticle}"
                LIKE 'Product%'
                ORDER BY "{Enums.MappingColumns.Id}" DESC
                LIMIT 1;
                """;
            var result = context.ExecuteScalar(existSql)!;
            productCount = int.Parse(result["Product".Length..]) + 1;
            var sql =
                $"INSERT INTO \"{Enums.Tables.ProductShopMapping}\" (MasterArticle) VALUES ('Product{productCount++}');";
            context.ExecuteNonQuery(sql);
        }
        finally
        {
            var getLast =
                $"SELECT * FROM \"{Enums.Tables.ProductShopMapping}\" ORDER BY \"{Enums.MappingColumns.Id}\" DESC;";
            var reader = context.CreateCommand(getLast).ExecuteReader().GetReader();
            reader.Read();

            var columnCount = reader.FieldCount;
            var columnNames = new string[columnCount];
            for (var i = 0; i < columnCount; i++)
                columnNames[i] = reader.GetName(i);

            const string idParameter = nameof(Enums.MappingColumns.Id);
            var row = new DynamicRow { Id = reader.GetInt32(reader.GetOrdinal(idParameter)) };

            for (var i = 0; i < columnCount; i++)
            {
                if (columnNames[i] == idParameter)
                    continue;
                row[columnNames[i]] = reader.IsDBNull(i) ? null : reader.GetValue(i).ToString();
            }

            rows.Insert(0, row);
            dataGrid.SelectedItem = rows[0];
            dataGrid.ScrollIntoView(rows.FirstOrDefault(), dataGrid.Columns.FirstOrDefault());
        }
    }
}
