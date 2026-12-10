namespace Core.Operations
{
    /// <summary>Этап запуска. Операции выполняются по этапам, а внутри этапа — в порядке регистрации.</summary>
    public enum RunPhase
    {
        /// <summary>Перенос данных из источников.</summary>
        Transfer,

        /// <summary>Правка уже перенесённых данных: наценка должна считаться от новой цены.</summary>
        Adjust,

        /// <summary>Проверка результата.</summary>
        Check,
    }
}
