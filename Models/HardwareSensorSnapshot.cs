using System;

namespace Kil0bitSystemMonitor.Models
{
    /// <summary>
    /// Неизменяемый снимок низкоуровневых аппаратных датчиков (БП, CPU, GPU, вентиляторы).
    /// </summary>
    public sealed record HardwareSensorSnapshot
    {
        public bool IsAvailable { get; init; }
        public string StatusMessage { get; init; } = "Unavailable";
        public string MotherboardName { get; init; } = "";

        // Напряжения блока питания и процессора (В)
        public float? Voltage12V { get; init; }
        public float? Voltage5V { get; init; }
        public float? Voltage33V { get; init; }
        public float? CpuVcore { get; init; }

        // Расширенные показатели CPU
        public float? CpuTemperature { get; init; }
        public float? CpuPowerWatts { get; init; }
        public float? CpuClockMhz { get; init; }

        // Расширенные показатели GPU
        public float? GpuUsagePercent { get; init; }
        public float? GpuTemperature { get; init; }
        public float? GpuHotSpotTemperature { get; init; }
        public float? GpuPowerWatts { get; init; }
        public float? GpuVramUsedMb { get; init; }
        public float? GpuVramTotalMb { get; init; }
        public float? GpuCoreVoltage { get; init; }
        public float? GpuCoreClockMhz { get; init; }
        public float? GpuFanPercent { get; init; }

        // Обороты вентиляторов материнской платы (RPM)
        public float? Fan1Rpm { get; init; }
        public float? Fan2Rpm { get; init; }

        public static HardwareSensorSnapshot Empty(string status) => new()
        {
            IsAvailable = false,
            StatusMessage = status
        };
    }

    /// <summary>
    /// Уровень критичности текущего значения метрики для цветовой индикации на оверлее.
    /// </summary>
    public enum MetricSeverity
    {
        Normal = 0,
        Warning = 1,
        Critical = 2
    }

    /// <summary>
    /// Проверка напряжений линий БП на соответствие допускам стандарта ATX (±5%).
    /// </summary>
    public static class PsuVoltageGuard
    {
        public static bool Is12VOutOfRange(float? voltage) =>
            voltage.HasValue && voltage.Value > 0f && (voltage.Value < 11.40f || voltage.Value > 12.60f);

        public static bool Is5VOutOfRange(float? voltage) =>
            voltage.HasValue && voltage.Value > 0f && (voltage.Value < 4.75f || voltage.Value > 5.25f);

        public static bool Is33VOutOfRange(float? voltage) =>
            voltage.HasValue && voltage.Value > 0f && (voltage.Value < 3.135f || voltage.Value > 3.465f);

        public static MetricSeverity Evaluate12V(float? voltage)
        {
            if (!voltage.HasValue || voltage.Value <= 0f) return MetricSeverity.Normal;
            if (Is12VOutOfRange(voltage)) return MetricSeverity.Critical;
            if (voltage.Value < 11.60f || voltage.Value > 12.40f) return MetricSeverity.Warning;
            return MetricSeverity.Normal;
        }

        public static MetricSeverity Evaluate5V(float? voltage)
        {
            if (!voltage.HasValue || voltage.Value <= 0f) return MetricSeverity.Normal;
            if (Is5VOutOfRange(voltage)) return MetricSeverity.Critical;
            if (voltage.Value < 4.82f || voltage.Value > 5.18f) return MetricSeverity.Warning;
            return MetricSeverity.Normal;
        }

        public static MetricSeverity Evaluate33V(float? voltage)
        {
            if (!voltage.HasValue || voltage.Value <= 0f) return MetricSeverity.Normal;
            if (Is33VOutOfRange(voltage)) return MetricSeverity.Critical;
            if (voltage.Value < 3.19f || voltage.Value > 3.41f) return MetricSeverity.Warning;
            return MetricSeverity.Normal;
        }
    }

    /// <summary>
    /// Единая оценка уровней повышенной (Warning) и максимальной (Critical) нагрузки для всех метрик.
    /// </summary>
    public static class MetricThresholdEvaluator
    {
        public static MetricSeverity EvaluateHigherIsWorse(float? value, float warningThreshold, float criticalThreshold)
        {
            if (!value.HasValue || float.IsNaN(value.Value) || float.IsInfinity(value.Value))
                return MetricSeverity.Normal;
            if (value.Value >= criticalThreshold) return MetricSeverity.Critical;
            if (value.Value >= warningThreshold) return MetricSeverity.Warning;
            return MetricSeverity.Normal;
        }

        public static MetricSeverity EvaluateCpuUsage(float percent) => EvaluateHigherIsWorse(percent, 80f, 95f);
        public static MetricSeverity EvaluateRamUsage(float percent) => EvaluateHigherIsWorse(percent, 80f, 92f);
        public static MetricSeverity EvaluateCpuTemp(float? celsius) => EvaluateHigherIsWorse(celsius, 75f, 88f);
        public static MetricSeverity EvaluateCpuPower(float? watts) => EvaluateHigherIsWorse(watts, 60f, 85f);

        public static MetricSeverity EvaluateGpuUsage(float percent) => EvaluateHigherIsWorse(percent, 85f, 97f);
        public static MetricSeverity EvaluateGpuTemp(float celsius) => celsius > 0f ? EvaluateHigherIsWorse(celsius, 75f, 85f) : MetricSeverity.Normal;
        public static MetricSeverity EvaluateGpuHotSpot(float? celsius) => EvaluateHigherIsWorse(celsius, 90f, 100f);
        public static MetricSeverity EvaluateGpuPower(float? watts) => EvaluateHigherIsWorse(watts, 140f, 162f);

        public static MetricSeverity EvaluateGpuVram(float? usedMb, float? totalMb)
        {
            if (!usedMb.HasValue || !totalMb.HasValue || totalMb.Value <= 0f) return MetricSeverity.Normal;
            float pct = (usedMb.Value / totalMb.Value) * 100f;
            return EvaluateHigherIsWorse(pct, 80f, 92f);
        }

        public static MetricSeverity EvaluateDiskSpace(float percent) => EvaluateHigherIsWorse(percent, 85f, 95f);
        public static MetricSeverity EvaluateDiskActivity(float percent) => EvaluateHigherIsWorse(percent, 80f, 95f);

        // Сеть (в KB/s): Warning >= 25 MB/s, Critical >= 80 MB/s
        public static MetricSeverity EvaluateNetSpeedKbps(float kbps) => EvaluateHigherIsWorse(kbps, 25f * 1024f, 80f * 1024f);

        public static MetricSeverity EvaluateFanRpm(float? rpm) => EvaluateHigherIsWorse(rpm, 2000f, 2800f);
    }
}
