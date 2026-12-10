using System.Globalization;
using Core.Enums;
using Core.Interfaces.Common;
using Core.Operations;
using Core.Properties;
using Localization;
using ReactiveUI;
using Ui.Interfaces;
using Ui.ModelView.Base;

namespace Ui.ModelView.Models.Tasks;

/// <summary>Процент наценки.</summary>
public sealed class MarkupEditor(
    ProductProcessingOptions options,
    ILocalizationService localizationService,
    IDialogService dialogService
) : ViewModelBase, ITaskEditor
{
    private string _value = string.Empty;

    public string OperationId => OperationIds.IncreasePrices;

    public string Value
    {
        get => _value;
        set
        {
            // Очищенное поле ввода отдаёт null.
            value ??= string.Empty;
            if (_value == value)
                return;
            _value = value;
            this.RaisePropertyChanged();
            this.RaisePropertyChanged(nameof(Summary));
            this.RaisePropertyChanged(nameof(ErrorText));
        }
    }

    public string? Summary =>
        TryParsePercent(Value, out _, out var multiplier)
            ? "+" + ((multiplier - 1) * 100).ToString("0.##", CultureInfo.CurrentCulture) + "%"
            : null;

    public string? ErrorText =>
        TryParsePercent(Value, out _, out _) ? null : string.Format(Loc.Instance["Errors.InvalidPercentText"], Value);

    /// <summary>
    /// Считает множитель наценки из поля ввода до запуска (раньше значение бралось
    /// только после первого запуска, и первый запуск цену не менял).
    /// </summary>
    public async Task<bool> PrepareRunAsync()
    {
        options.PriceIncreaseMultiplier = 1;

        if (!TryParsePercent(Value, out var input, out var multiplier))
        {
            var title = localizationService.GetErrorString("InvalidPercent");
            await dialogService.ShowDefaultDialogAsync(title, ErrorText!, MyIcon.Error);
            return false;
        }

        if (input > ProductProcessingOptions.ConfirmIncreaseAbove)
        {
            var title = localizationService.GetMessageString("Confirm");
            var msg = string.Format(
                localizationService.GetMessageString("ConfirmText"),
                input.ToString(CultureInfo.InvariantCulture)
            );
            // Раньше «Да» превращало наценку в ×0.01, то есть цены падали в 100 раз.
            if (!await dialogService.QuestionDialogAsync(title, msg, MyIcon.Question))
                return false;
        }

        options.PriceIncreaseMultiplier = multiplier;
        return true;
    }

    /// <summary>
    /// Разбирает процент наценки: «10» и «110» означают +10%, «250» — +150% и т.д.
    /// </summary>
    public static bool TryParsePercent(string? text, out decimal input, out decimal multiplier)
    {
        multiplier = 1;
        return decimal.TryParse(
                text?.Trim().Replace(',', '.'),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out input
            ) && ProductProcessingOptions.TryGetPriceMultiplier(input, out multiplier);
    }
}
