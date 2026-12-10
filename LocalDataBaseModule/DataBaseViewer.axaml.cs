using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Core.Interfaces.DataBase;
using Core.Interfaces.Shop;
using LocalDataBaseModule.Extensions;
using LocalDataBaseModule.Persistance.Models;
using static LocalDataBaseModule.Persistance.Enums;

namespace LocalDataBaseModule;

/// <summary>
/// Окно редактирования связей артикулов. Правки ячеек пишутся в БД не сразу, а пачкой
/// (<see cref="IDatabaseUpdateManager"/>); перед добавлением строки и закрытием окна — принудительно.
/// </summary>
public partial class DataBaseViewer : Window
{
    private IDatabaseUpdateManager? _updateManager;
    private ISqliteDbContext? _connection;
    private DataGridBuilder? _gridBuilder;

    private ObservableCollection<DynamicRow> Rows { get; } = [];
    private int _productCounter;

#if DESIGNER
    public DataBaseViewer()
    {
        InitializeComponent();
    }
#endif

    public DataBaseViewer(
        IDataBaseInitializer dataBaseInitializer,
        IShopStorage shopStorage,
        ISqliteDbContext sqliteDbContext,
        IDatabaseUpdateManager updateManager
    )
    {
        dataBaseInitializer.InitializeDatabase();
        _connection = sqliteDbContext;
        _updateManager = updateManager;
        _gridBuilder = new DataGridBuilder(_connection);
        InitializeComponent();

        Table.ItemsSource = Rows;
        _gridBuilder.CreateDataGridColumns(Table, shopStorage.GetShopNames(), _updateManager);

        Initialize();
        Closing += Window_Closing;
    }

    private void Initialize()
    {
        var sql = $@"SELECT * FROM {Tables.ProductShopMapping} ORDER BY {MappingColumns.Id} DESC;";
        new DataGridLoader(_connection!).LoadToDataGrid(sql, Rows);
        _productCounter = Rows.Count + 1;
    }

    private void AddNewProduct_Click(object? sender, RoutedEventArgs e)
    {
        // Новая строка перечитывается из БД — сначала дописываем отложенные правки.
        _updateManager?.FlushNow();
        _gridBuilder?.AddNewProductRow(Table, Rows, ref _productCounter);
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _updateManager?.FlushNow();
    }

    private void TextBox_OnTextChanging(object? sender, TextChangingEventArgs e)
    {
        if (sender is TextBox textBox)
            DataGridExtensions.SearchExtension(textBox, Table, Rows);
    }
}
