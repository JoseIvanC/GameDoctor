
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GameDoctor
{
    // Datos registrados durante el juego.
    public record MuestraRendimiento(
        DateTime Momento,
        double Fps,
        double? TemperaturaCpu,
        double? TemperaturaGpu,
        double? UsoCpu,
        double? UsoGpu,
        double? UsoRam
    );

    public static class MotorDiagnostico
    {
        public static string Analizar(
            IReadOnlyList<MuestraRendimiento> muestras)
        {
            if (muestras.Count < 20)
                return "No hay datos suficientes.\n" +
                       "Registra al menos 20 segundos de juego.";

            var caidas = new List<MuestraRendimiento>();

            // Detectar muestras con una reducción de FPS
            // superior al 30 % respecto a las 8 anteriores.
            for (int i = 8; i < muestras.Count; i++)
            {
                double referencia = muestras
                    .Skip(i - 8)
                    .Take(8)
                    .Average(x => x.Fps);

                if (referencia > 0 &&
                    muestras[i].Fps < referencia * 0.70)
                {
                    caidas.Add(muestras[i]);
                }
            }

            var resultado = new StringBuilder();

            resultado.AppendLine("DIAGNÓSTICO GAMEDOCTOR");
            resultado.AppendLine();
            resultado.AppendLine(
                $"Muestras analizadas: {muestras.Count}");

            resultado.AppendLine(
                $"Muestras con caída de FPS: {caidas.Count}");
            resultado.AppendLine();

            if (caidas.Count < 2)
            {
                resultado.AppendLine(
                    "No hay suficientes caídas para relacionar " +
                    "el rendimiento con el hardware.");

                resultado.AppendLine(
                    "Realiza una captura más larga durante " +
                    "una partida con problemas.");

                return resultado.ToString();
            }

            var hallazgos = new List<string>();

            int cpuCaliente = caidas.Count(x =>
                x.TemperaturaCpu.HasValue &&
                x.TemperaturaCpu.Value >= 85);

            if (cpuCaliente >= 2)
            {
                hallazgos.Add(
                    "POSIBLE PROBLEMA TÉRMICO DE CPU\n" +
                    $"Evidencia: {cpuCaliente} muestras con " +
                    "caída de FPS y CPU a 85 °C o más.\n" +
                    "Qué revisar: frecuencia del procesador, " +
                    "refrigeración, disipador y ventiladores.\n" +
                    "Importante: todavía no se ha confirmado " +
                    "limitación térmica.");
            }

            int ramAlta = caidas.Count(x =>
                x.UsoRam.HasValue &&
                x.UsoRam.Value >= 90);

            if (ramAlta >= 2)
            {
                hallazgos.Add(
                    "POSIBLE PRESIÓN DE MEMORIA RAM\n" +
                    $"Evidencia: {ramAlta} muestras con " +
                    "caída de FPS y RAM al 90 % o más.\n" +
                    "Qué revisar: aplicaciones abiertas, " +
                    "memoria disponible y paginación.\n" +
                    "No se recomienda comprar más RAM " +
                    "sin realizar estas comprobaciones.");
            }

            int cpuAlta = caidas.Count(x =>
                x.UsoCpu.HasValue &&
                x.UsoCpu.Value >= 85);

            if (cpuAlta >= 2)
            {
                hallazgos.Add(
                    "CARGA ELEVADA DEL PROCESADOR\n" +
                    $"Evidencia: {cpuAlta} muestras con " +
                    "caída de FPS y uso de CPU del 85 % o más.\n" +
                    "Qué revisar: carga por núcleo, " +
                    "procesos en segundo plano y frecuencias.\n" +
                    "Esto no confirma por sí solo " +
                    "un cuello de botella.");
            }

            int gpuAlta = caidas.Count(x =>
                x.UsoGpu.HasValue &&
                x.UsoGpu.Value >= 95);

            if (gpuAlta >= 2)
            {
                hallazgos.Add(
                    "POSIBLE LIMITACIÓN GRÁFICA\n" +
                    $"Evidencia: {gpuAlta} muestras con " +
                    "caída de FPS y GPU al 95 % o más.\n" +
                    "Qué revisar: resolución, calidad gráfica, " +
                    "frecuencias y tiempos de procesamiento.\n" +
                    "Un uso elevado de GPU no significa " +
                    "que la tarjeta esté dañada.");
            }

            if (hallazgos.Count == 0)
            {
                resultado.AppendLine(
                    "No se identificó una causa clara " +
                    "con los sensores actuales.");

                resultado.AppendLine(
                    "Próximas pruebas: frecuencia de CPU, " +
                    "uso por núcleo, paginación y procesos activos.");
            }
            else
            {
                resultado.AppendLine(
                    "POSIBLES CAUSAS A INVESTIGAR");
                resultado.AppendLine();

                for (int i = 0;
                     i < Math.Min(3, hallazgos.Count); i++)
                {
                    resultado.AppendLine(
                        $"{i + 1}. {hallazgos[i]}");
                    resultado.AppendLine();
                }
            }

            resultado.AppendLine();
            resultado.AppendLine(
                "Estos resultados son indicios, " +
                "no diagnósticos definitivos.");

            resultado.AppendLine(
                "Cambiar de ventana o cerrar el juego " +
                "puede producir caídas artificiales.");

            return resultado.ToString();
        }
    }
}
