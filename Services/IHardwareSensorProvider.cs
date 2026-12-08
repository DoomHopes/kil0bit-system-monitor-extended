using System;
using Kil0bitSystemMonitor.Models;

namespace Kil0bitSystemMonitor.Services
{
    /// <summary>
    /// Контракт источника низкоуровневых аппаратных датчиков (БП, CPU, GPU, вентиляторы).
    /// </summary>
    public interface IHardwareSensorProvider : IDisposable
    {
        bool IsAvailable { get; }
        string StatusMessage { get; }

        /// <summary>
        /// Выполняет опрос аппаратных датчиков и возвращает неизменяемый снимок значений.
        /// </summary>
        HardwareSensorSnapshot ReadSnapshot();
    }
}
