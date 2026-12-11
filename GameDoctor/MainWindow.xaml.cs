using System;
using System.Windows;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using System.ComponentModel;
using Microsoft.Win32;
using System.Collections.Generic;
using ClosedXML.Excel;
using System.Collections.ObjectModel;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
using System.Linq;


namespace GameDoctor
{
    public partial class MainWindow : Window
    {

        private sealed record JuegoAbierto(int Id, string Ejecutable, string Titulo)
        {
            public string Etiqueta => string.IsNullOrWhiteSpace(Titulo)
                ? $"{Ejecutable} (PID {Id})"
                : $"{Titulo} — {Ejecutable} (PID {Id})";
        }

        private JuegoAbierto? JuegoSeleccionado =>
            ComboJuegos.SelectedItem is JuegoAbierto juego &&
            ComboJuegos.Text.Equals(juego.Etiqueta, StringComparison.Ordinal)
                ? juego
                : null;

        private void BuscarJuegos(object sender, RoutedEventArgs e)
        {
            var anterior = JuegoSeleccionado;
            string textoAnterior = anterior?.Ejecutable ?? ComboJuegos.Text;
            var juegos = new List<JuegoAbierto>();

            foreach (Process proceso in Process.GetProcesses())
            {
                using (proceso)
                {
                    try
                    {
                        if (proceso.Id == Environment.ProcessId ||
                            proceso.MainWindowHandle == IntPtr.Zero)
                        {
                            continue;
                        }

                        juegos.Add(new JuegoAbierto(proceso.Id, proceso.ProcessName + ".exe",
                            proceso.MainWindowTitle));
                    }
                    catch (InvalidOperationException)
                    {
                        // El proceso pudo cerrarse mientras se actualizaba la lista.
                    }
                    catch (Win32Exception)
                    {
                        // Windows puede impedir la consulta de una ventana.
                    }
                }
            }

            ComboJuegos.ItemsSource = juegos.OrderBy(x => x.Etiqueta,
                StringComparer.CurrentCultureIgnoreCase).ToList();
            ComboJuegos.SelectedItem = juegos.FirstOrDefault(x =>
                anterior is not null && x.Id == anterior.Id &&
                x.Ejecutable == anterior.Ejecutable);

            if (ComboJuegos.SelectedItem is null)
                ComboJuegos.Text = textoAnterior;

            if (juegos.Count == 0)
                MessageBox.Show(this, "Abre una partida y vuelve a buscar, o escribe el nombre de su ejecutable.");
            else
                ComboJuegos.IsDropDownOpen = true;
        }

        private JuegoAbierto? ObtenerJuegoParaCapturar()
        {
            var seleccionado = JuegoSeleccionado;
            string ejecutable = seleccionado?.Ejecutable ??
                LectorPresentMon.NormalizarEjecutable(ComboJuegos.Text);
            if (ejecutable.Length == 0)
            {
                MessageBox.Show(this, "Abre la partida y elige su ejecutable en Buscar juegos abiertos.");
                return null;
            }

            var candidatos = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ejecutable));
            try
            {
                var ids = candidatos.Select(x => x.Id)
                    .Where(id => id != Environment.ProcessId).ToList();
                if (seleccionado is not null && ids.Contains(seleccionado.Id))
                    return seleccionado;

                if (seleccionado is null && ids.Count == 1)
                    return new JuegoAbierto(ids[0], ejecutable, "");

                string mensaje = ids.Count == 0 || seleccionado is not null
                    ? $"Abre la partida de {ejecutable} y actualiza la lista de juegos."
                    : $"Hay varios procesos llamados {ejecutable}. Elige la ventana de la partida en la lista.";
                MessageBox.Show(this, mensaje);
                return null;
            }
            finally
            {
                foreach (var candidato in candidatos)
                    candidato.Dispose();
            }
        }

        private JuegoAbierto? juegoActual;

        private void GenerarDiagnostico(
            object sender, RoutedEventArgs e)
        {
            string resultado = MotorDiagnostico.Analizar(
                muestrasDiagnostico);

            ResultadoDiagnostico.Text = juegoActual is null
                ? resultado
                : $"{juegoActual.Ejecutable}{Environment.NewLine}{Environment.NewLine}{resultado}";
        }

        private readonly List<MuestraRendimiento> muestrasDiagnostico
    = new();
        private readonly ObservableCollection<double> datosFps = new();

        public ISeries[] SeriesFps { get; } = Array.Empty<ISeries>();

        public Axis[] EjesX { get; } =
        {
    new Axis
    {
        Name = "Lecturas",
        NamePaint = new SolidColorPaint(
            SKColor.Parse("#CBD5E1")),

        LabelsPaint = new SolidColorPaint(
            SKColor.Parse("#CBD5E1")),

        SeparatorsPaint = new SolidColorPaint(
            SKColor.Parse("#334155")),

        TextSize = 12
    }
};

        public Axis[] EjesY { get; } =
        {
    new Axis
    {
        Name = "FPS",
        NamePaint = new SolidColorPaint(
            SKColor.Parse("#CBD5E1")),

        LabelsPaint = new SolidColorPaint(
            SKColor.Parse("#CBD5E1")),

        SeparatorsPaint = new SolidColorPaint(
            SKColor.Parse("#334155")),

        TextSize = 12
    }
};

        private void AbrirHistorialFps(
    object sender, RoutedEventArgs e)

        {

            string ruta = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "GameDoctor", "HistorialGameDoctor.xlsx");

            if (!File.Exists(ruta))
            {
                MessageBox.Show(
                    "Todavía no hay sesiones guardadas.");
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = ruta,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "No se pudo abrir el historial: " + ex.Message);
            }
        }
        private void GuardarSesionFps()
        {
            if (sesionGuardada || segundosAnalizados == 0)
                return;

            try
            {
                string carpeta = Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "GameDoctor");

                Directory.CreateDirectory(carpeta);

                string ruta = Path.Combine(
                    carpeta, "HistorialGameDoctor.xlsx");

                bool nuevo = !File.Exists(ruta);

                using var libro = nuevo
                    ? new XLWorkbook()
                    : new XLWorkbook(ruta);

                var hoja = nuevo
                    ? libro.Worksheets.Add("Sesiones")
                    : libro.Worksheet("Sesiones");

                if (nuevo)
                {
                    string[] encabezados =
                    {
                "Fecha",
                "Duración (s)",
                "FPS mínimo",
                "FPS máximo",
                "FPS promedio",
                "Picos",
                "Frametime máx. (ms)",
                "Caídas bruscas"
            };

                    for (int i = 0; i < encabezados.Length; i++)
                    {
                        hoja.Cell(1, i + 1).Value = encabezados[i];
                    }
                }

                int fila = (hoja.LastRowUsed()?.RowNumber() ?? 1) + 1;

                double promedio = sumaPromediosFps
                    / segundosAnalizados;

                double duracion = (DateTime.Now -
                    inicioSesionFps).TotalSeconds;

                double maximoMs;
                int picos;

                lock (bloqueoFps)
                {
                    maximoMs = maxFrametimeMs;
                    picos = contadorPicos;
                }

                // Guardar los resultados en columnas separadas.
                hoja.Cell(fila, 1).Value = DateTime.Now;
                hoja.Cell(fila, 2).Value = Math.Round(duracion, 1);
                hoja.Cell(fila, 3).Value = Math.Round(minimoFps, 1);
                hoja.Cell(fila, 4).Value = Math.Round(maximoFps, 1);
                hoja.Cell(fila, 5).Value = Math.Round(promedio, 1);
                hoja.Cell(fila, 6).Value = picos;
                hoja.Cell(fila, 7).Value = Math.Round(maximoMs, 1);
                hoja.Cell(fila, 8).Value = caidasBruscas;

                // Crear una tabla con colores y filtros.
                var tabla = nuevo
                    ? hoja.Range(1, 1, fila, 8)
                          .CreateTable("TablaSesiones")
                    : hoja.Table("TablaSesiones");

                if (!nuevo)
                    tabla.Resize(1, 1, fila, 8);

                tabla.Theme = XLTableTheme.TableStyleMedium2;

                // Diseño de los encabezados.
                var encabezado = hoja.Range("A1:H1");

                encabezado.Style.Font.Bold = true;
                encabezado.Style.Font.FontColor = XLColor.White;
                encabezado.Style.Fill.BackgroundColor =
                    XLColor.FromHtml("#17365D");

                hoja.Row(1).Height = 28;

                // Formatos de fecha y números.
                hoja.Range($"A2:A{fila}").Style.DateFormat.Format =
                    "dd/MM/yyyy HH:mm:ss";

                hoja.Range($"B2:E{fila}").Style.NumberFormat.Format =
                    "0.0";

                hoja.Range($"G2:G{fila}").Style.NumberFormat.Format =
                    "0.0";

                // Ajustar el tamaño de las columnas.
                hoja.Columns(1, 8).AdjustToContents();

                hoja.Column(1).Width = 23;
                hoja.Column(2).Width = 17;
                hoja.Column(3).Width = 17;
                hoja.Column(4).Width = 17;
                hoja.Column(5).Width = 18;
                hoja.Column(6).Width = 12;
                hoja.Column(7).Width = 24;
                hoja.Column(8).Width = 19;

                // Mantener los títulos visibles al desplazarse.
                hoja.SheetView.FreezeRows(1);

                libro.SaveAs(ruta);

                sesionGuardada = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Error al guardar el historial: " + ex.Message);
            }
        }
        private readonly Computer computer;
        private readonly DispatcherTimer timer;
        private bool iniciado = false;
        private void AnalizarCaptura(object sender, RoutedEventArgs e)
        {
            var dialogo = new OpenFileDialog
            {
                Title = "Abrir captura de PresentMon",
                Filter = "Capturas de PresentMon (*.csv)|*.csv"
            };

            if (dialogo.ShowDialog(this) != true)
                return;

            try
            {
                var lector = new LectorPresentMon();
                var juegos = new Dictionary<string, Dictionary<(int?, string), ResumenFotogramas>>(
                    StringComparer.OrdinalIgnoreCase);

                foreach (string linea in File.ReadLines(dialogo.FileName))
                {
                    if (lector.LeerLinea(linea) is not FotogramaPresentMon cuadro)
                        continue;

                    if (!juegos.TryGetValue(cuadro.Aplicacion, out var cadenas))
                    {
                        cadenas = new();
                        juegos.Add(cuadro.Aplicacion, cadenas);
                    }

                    var clave = (cuadro.IdProceso, cuadro.Cadena);
                    if (!cadenas.TryGetValue(clave, out var resumen))
                    {
                        resumen = new();
                        cadenas.Add(clave, resumen);
                    }

                    resumen.Agregar(cuadro.Milisegundos);
                }

                if (!lector.TieneEncabezado || juegos.Count == 0)
                {
                    MessageBox.Show(this, lector.TieneEncabezado
                        ? "El CSV no contiene fotogramas válidos."
                        : "El CSV requiere Application y MsBetweenPresents o FrameTime.");
                    return;
                }

                string ejecutable = JuegoSeleccionado?.Ejecutable ??
                    LectorPresentMon.NormalizarEjecutable(ComboJuegos.Text);
                if (juegos.Count == 1)
                    ejecutable = juegos.Keys.Single();

                if (!juegos.TryGetValue(ejecutable, out var cadenasJuego))
                {
                    string nombres = string.Join(", ", juegos.Keys.Take(8));
                    if (juegos.Count > 8)
                        nombres += ", …";

                    MessageBox.Show(this, $"La captura incluye {nombres}.\n" +
                        "Escribe o selecciona uno de esos ejecutables y abre el CSV de nuevo.");
                    return;
                }

                var principal = cadenasJuego.Values.MaxBy(x => x.Cantidad)!;
                FpsValue.Text = $"{principal.Fps:F1} FPS";
                FpsEstado.Text = $"{ejecutable} · CSV · {principal.Cantidad:N0} fotogramas";
                MaxFrametime.Text = $"Frametime máximo: {principal.MaximoMs:F1} ms";
                PicosFrametime.Text = $"Picos de frametime: {principal.Picos}";
                ResumenFps.Text = "Mín: -- | Máx: -- | Prom: --";
                CaidasFps.Text = "Caídas bruscas: --";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"Error al leer el CSV. {ex.Message}");
            }
        }

        private Process? presentMon;
        private string? rutaPresentMon;
        private string? avisoPresentMon;
        private readonly string sesionPresentMon = $"GameDoctorFPS-{Environment.ProcessId}";
        private readonly DispatcherTimer relojFps = new();
        private readonly object bloqueoFps = new();
        private readonly Dictionary<string, ResumenFotogramas> cuadrosPorCadena = new(
            StringComparer.OrdinalIgnoreCase);
        private int contadorPicos;
        private double maxFrametimeMs;
        private readonly Queue<double> ultimosFps = new();

        private int segundosAnalizados = 0;
        private double sumaPromediosFps = 0;
        private double minimoFps = double.MaxValue;
        private double maximoFps = 0;

        private int caidasBruscas = 0;
        private bool caidaActiva = false;
        private DateTime inicioSesionFps;
        private bool sesionGuardada = true;

        private void MostrarFpsVivos()
        {
            if (presentMon is not Process captura || juegoActual is not JuegoAbierto juego)
                return;

            bool finalizado = captura.HasExited;
            if (finalizado)
                captura.WaitForExit();

            ResumenFotogramas? principal;
            string? aviso;
            lock (bloqueoFps)
            {
                principal = cuadrosPorCadena.Values.MaxBy(x => x.Cantidad);
                cuadrosPorCadena.Clear();
                aviso = avisoPresentMon;
            }

            if (principal is not null)
                MostrarMuestraFps(principal, juego.Ejecutable);
            else
            {
                ultimosFps.Clear();
                caidaActiva = false;
                FpsValue.Text = "--";
                FpsEstado.Text = DateTime.Now - inicioSesionFps < TimeSpan.FromSeconds(6)
                    ? $"Esperando fotogramas de {juego.Ejecutable}…"
                    : $"Sin fotogramas de {juego.Ejecutable}. Vuelve a la partida y comprueba que elegiste su ventana.";
            }

            if (finalizado)
            {
                int codigo = captura.ExitCode;
                string estado = codigo == 0
                    ? $"Captura finalizada · {juego.Ejecutable}"
                    : $"PresentMon cerró la captura (código {codigo}).";
                if (aviso?.Contains("access denied", StringComparison.OrdinalIgnoreCase) == true)
                    estado = "Windows denegó el acceso a PresentMon. Abre GameDoctor como administrador.";
                else if (codigo != 0 && !string.IsNullOrWhiteSpace(aviso))
                    estado += $" {aviso}";

                DetenerFpsVivo(estado);
            }
        }

        private void MostrarMuestraFps(ResumenFotogramas muestra, string ejecutable)
        {
            double fps = muestra.Fps;
            RegistrarMuestraDiagnostico(fps);

            datosFps.Add(fps);
            if (datosFps.Count > 60)
                datosFps.RemoveAt(0);

            if (ultimosFps.Count >= 5)
            {
                double referencia = ultimosFps.Average();
                if (fps < referencia * 0.65 && !caidaActiva)
                {
                    caidasBruscas++;
                    caidaActiva = true;
                }
                else if (fps >= referencia * 0.85)
                {
                    caidaActiva = false;
                }
            }

            ultimosFps.Enqueue(fps);
            if (ultimosFps.Count > 5)
                ultimosFps.Dequeue();

            segundosAnalizados++;
            sumaPromediosFps += fps;
            minimoFps = Math.Min(minimoFps, fps);
            maximoFps = Math.Max(maximoFps, fps);
            maxFrametimeMs = Math.Max(maxFrametimeMs, muestra.MaximoMs);
            contadorPicos += muestra.Picos;

            FpsValue.Text = $"{fps:F0} FPS";
            FpsEstado.Text = $"En vivo · {ejecutable}";
            ResumenFps.Text = $"Mín: {minimoFps:F0} | Máx: {maximoFps:F0} | " +
                $"Prom: {sumaPromediosFps / segundosAnalizados:F0}";
            MaxFrametime.Text = $"Frametime máximo: {maxFrametimeMs:F1} ms";
            PicosFrametime.Text = $"Picos de frametime: {contadorPicos}";
            CaidasFps.Text = $"Caídas bruscas: {caidasBruscas}";
        }

        private string? LocalizarPresentMon()
        {
            string descargas = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            string[] candidatos =
            {
                Path.Combine(AppContext.BaseDirectory, "PresentMon.exe"),
                Path.Combine(AppContext.BaseDirectory, "PresentMon-2.6.1-x64.exe"),
                Path.Combine(descargas, "PresentMon-2.6.1-x64.exe")
            };

            if (!File.Exists(rutaPresentMon))
                rutaPresentMon = candidatos.FirstOrDefault(File.Exists);

            if (rutaPresentMon is not null)
                return rutaPresentMon;

            var dialogo = new OpenFileDialog
            {
                Title = "Selecciona el ejecutable de consola de PresentMon",
                Filter = "PresentMon (PresentMon*.exe)|PresentMon*.exe",
                InitialDirectory = descargas
            };

            if (dialogo.ShowDialog(this) == true)
                rutaPresentMon = dialogo.FileName;

            return rutaPresentMon;
        }

        private void CambiarFpsVivo(object sender, RoutedEventArgs e)
        {
            if (presentMon is not null)
            {
                DetenerFpsVivo();
                return;
            }

            JuegoAbierto? juego = ObtenerJuegoParaCapturar();
            if (juego is null || LocalizarPresentMon() is not string ruta)
                return;

            var lector = new LectorPresentMon();
            var configuracion = new ProcessStartInfo
            {
                FileName = ruta,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            configuracion.ArgumentList.Add("--process_id");
            configuracion.ArgumentList.Add(juego.Id.ToString(CultureInfo.InvariantCulture));
            configuracion.ArgumentList.Add("--output_stdout");
            configuracion.ArgumentList.Add("--no_console_stats");
            configuracion.ArgumentList.Add("--session_name");
            configuracion.ArgumentList.Add(sesionPresentMon);
            configuracion.ArgumentList.Add("--stop_existing_session");
            configuracion.ArgumentList.Add("--terminate_on_proc_exit");

            var proceso = new Process { StartInfo = configuracion };
            proceso.OutputDataReceived += (_, args) =>
                ProcesarLineaFps(proceso, juego, lector, args.Data);
            proceso.ErrorDataReceived += (_, args) =>
            {
                if (string.IsNullOrWhiteSpace(args.Data))
                    return;

                lock (bloqueoFps)
                {
                    string aviso = args.Data.Trim();
                    if (ReferenceEquals(presentMon, proceso) &&
                        (avisoPresentMon is null || aviso.StartsWith("error:", StringComparison.OrdinalIgnoreCase)))
                    {
                        avisoPresentMon = aviso;
                    }
                }
            };

            try
            {
                if (!proceso.Start())
                    throw new InvalidOperationException("No se pudo iniciar PresentMon.");

                lock (bloqueoFps)
                {
                    presentMon = proceso;
                    cuadrosPorCadena.Clear();
                    avisoPresentMon = null;
                }

                proceso.BeginOutputReadLine();
                proceso.BeginErrorReadLine();

                juegoActual = juego;
                inicioSesionFps = DateTime.Now;
                sesionGuardada = false;
                segundosAnalizados = 0;
                sumaPromediosFps = 0;
                minimoFps = double.MaxValue;
                maximoFps = 0;
                maxFrametimeMs = 0;
                contadorPicos = 0;
                caidasBruscas = 0;
                caidaActiva = false;
                ultimosFps.Clear();
                datosFps.Clear();
                muestrasDiagnostico.Clear();

                ResultadoDiagnostico.Text = $"Capturando {juego.Ejecutable}. Registra al menos 20 segundos de partida.";
                ResumenFps.Text = "Mín: -- | Máx: -- | Prom: --";
                CaidasFps.Text = "Caídas bruscas: 0";
                PicosFrametime.Text = "Picos de frametime: 0";
                MaxFrametime.Text = "Frametime máximo: -- ms";
                BtnFpsVivo.Content = "Detener FPS en vivo";
                ComboJuegos.IsEnabled = false;
                BtnBuscarJuegos.IsEnabled = false;
                BtnImportarCaptura.IsEnabled = false;
                FpsValue.Text = "--";
                FpsEstado.Text = $"Esperando fotogramas de {juego.Ejecutable}…";
                relojFps.Start();
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                if (ReferenceEquals(presentMon, proceso))
                    DetenerFpsVivo();
                else
                    proceso.Dispose();

                MessageBox.Show(this, $"No se pudo iniciar PresentMon. {ex.Message}");
            }
        }

        private void ProcesarLineaFps(Process origen, JuegoAbierto juego, LectorPresentMon lector, string? linea)
        {
            lock (bloqueoFps)
            {
                if (!ReferenceEquals(presentMon, origen) ||
                    lector.LeerLinea(linea) is not FotogramaPresentMon cuadro ||
                    !cuadro.CoincideCon(juego.Id, juego.Ejecutable))
                {
                    return;
                }

                if (!cuadrosPorCadena.TryGetValue(cuadro.Cadena, out var resumen))
                {
                    resumen = new();
                    cuadrosPorCadena.Add(cuadro.Cadena, resumen);
                }

                resumen.Agregar(cuadro.Milisegundos);
            }
        }

        private void DetenerFpsVivo(string estado = "Captura detenida")
        {
            relojFps.Stop();
            Process? proceso;
            lock (bloqueoFps)
            {
                proceso = presentMon;
                presentMon = null;
                cuadrosPorCadena.Clear();
            }

            if (proceso is null)
                return;

            using (proceso)
            {
                if (!proceso.HasExited)
                    CerrarPresentMon(proceso);
            }

            BtnFpsVivo.Content = "Iniciar FPS en vivo";
            ComboJuegos.IsEnabled = true;
            BtnBuscarJuegos.IsEnabled = true;
            BtnImportarCaptura.IsEnabled = true;
            FpsValue.Text = "--";
            FpsEstado.Text = estado;
            GuardarSesionFps();
        }

        private void CerrarPresentMon(Process proceso)
        {
            var salida = new ProcessStartInfo
            {
                FileName = proceso.StartInfo.FileName,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            salida.ArgumentList.Add("--session_name");
            salida.ArgumentList.Add(sesionPresentMon);
            salida.ArgumentList.Add("--terminate_existing_session");

            try
            {
                using var cierre = Process.Start(salida);
                cierre?.WaitForExit(500);
                if (cierre is { HasExited: false })
                    cierre.Kill();
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                Debug.WriteLine(ex.Message);
            }

            try
            {
                if (!proceso.WaitForExit(500))
                    proceso.Kill();
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        public MainWindow()


        {
            InitializeComponent();

            SeriesFps = new ISeries[]
            {
    new LineSeries<double>
    {
        Name = "FPS",
        Values = datosFps,

        Stroke = new SolidColorPaint(
            SKColor.Parse("#38BDF8"))
        {
            StrokeThickness = 3
        },

        Fill = null,
        GeometrySize = 0
    }
            };


            DataContext = this;
            relojFps.Interval = TimeSpan.FromSeconds(1);
            relojFps.Tick += (s, e) => MostrarFpsVivos();

            computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true
            };

            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(1);

            timer.Tick += (s, e) => ActualizarSensores();

            Closed += (s, e) =>
            {
                DetenerFpsVivo();
                DetenerMonitoreo();
            };

        }

        private void IniciarDiagnostico(
            object sender, RoutedEventArgs e)
        {
            if (iniciado)
            {
                DetenerMonitoreo();
                return;
            }

            try
            {
                computer.Open();
                iniciado = true;

                Estado.Text = "Monitoreando";
                BtnDiagnostico.Content = "Detener monitoreo";

                ActualizarSensores();

                if (iniciado)
                    timer.Start();
            }
            catch (Exception ex)
            {
                DetenerMonitoreo();
                MessageBox.Show(ex.Message);
            }
        }

        private void DetenerMonitoreo()
        {
            timer.Stop();

            if (iniciado)
                computer.Close();

            iniciado = false;

            Estado.Text = "Detenido";
            BtnDiagnostico.Content = "Iniciar monitoreo";
        }

        private void ActualizarSensores()
        {
            try
            {
                CpuTemp.Text = "-- °C";
                CpuLoad.Text = "Uso: -- %";
                GpuTemp.Text = "-- °C";
                GpuLoad.Text = "Uso: -- %";
                RamUsage.Text = "-- GB";
                RamLoad.Text = "Uso: -- %";
                VramUsage.Text = "-- GB";

                foreach (var hardware in computer.Hardware)
                {
                    hardware.Update();

                    if (hardware.HardwareType == HardwareType.Cpu)
                    {
                        string name = hardware.Name;
                        CpuName.Text = name;

                        float? temperaturaCpu = null;

                        foreach (var sensor in hardware.Sensors)
                        {
                            if (sensor.SensorType != SensorType.Temperature ||
                                !sensor.Value.HasValue ||
                                sensor.Value.Value <= 0)
                                continue;

                            if (sensor.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase) ||
                                sensor.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase) ||
                                sensor.Name.Contains("Package", StringComparison.OrdinalIgnoreCase) ||
                                sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))
                            {
                                temperaturaCpu = sensor.Value;
                                break;
                            }
                        }

                        CpuTemp.Text = Temperatura(temperaturaCpu);
                        CpuLoad.Text = "Uso: " + Formato(
                            Leer(hardware, SensorType.Load,
                                "CPU Total"), "%");
                    }

                    if (hardware.HardwareType == HardwareType.GpuAmd
                        || hardware.HardwareType == HardwareType.GpuNvidia)
                    {
                        GpuName.Text = hardware.Name;

                        GpuTemp.Text = Temperatura(
                            Leer(hardware, SensorType.Temperature,
                                "GPU Core"));

                        GpuLoad.Text = "Uso: " + Formato(
                            Leer(hardware, SensorType.Load,
                                "GPU Core"), "%");

                        float? usada = MemoriaGpu(hardware,
                            "D3D Dedicated Memory Used",
                            "GPU D3D Memory Dedicated",
                            "GPU Memory Used");

                        float? total = MemoriaGpu(hardware,
                            "GPU Memory Total");

                        if (usada.HasValue && total.HasValue)
                            VramUsage.Text =
                                $"{usada:F1} / {total:F1} GB";
                        else
                            VramUsage.Text = Formato(usada, "GB");
                    }

                    if (hardware.HardwareType == HardwareType.Memory)
                    {
                        float? usada = Leer(hardware,
                            SensorType.Data, "Memory Used");

                        float? libre = Leer(hardware,
                            SensorType.Data, "Memory Available");

                        if (usada.HasValue && libre.HasValue)
                            RamUsage.Text =
                                $"{usada:F1} / {usada + libre:F1} GB";

                        RamLoad.Text = "Uso: " + Formato(
                            Leer(hardware, SensorType.Load,
                                "Memory"), "%");
                    }
                }
            }
            catch (Exception ex)
            {
                DetenerMonitoreo();
                MessageBox.Show(ex.Message);
            }
        }

        private float? Leer(IHardware hardware,
            SensorType tipo, params string[] nombres)
        {
            foreach (string nombre in nombres)
            {
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == tipo
                        && sensor.Name == nombre
                        && sensor.Value.HasValue)
                    {
                        return sensor.Value;
                    }
                }
            }

            return null;
        }

        private float? MemoriaGpu(IHardware hardware,
            params string[] nombres)
        {
            foreach (string nombre in nombres)
            {
                float? mb = Leer(hardware,
                    SensorType.SmallData, nombre);

                if (mb.HasValue)
                    return mb / 1024f;

                float? gb = Leer(hardware,
                    SensorType.Data, nombre);

                if (gb.HasValue)
                    return gb;
            }

            return null;
        }

        private string Formato(float? valor, string unidad)
        {
            return valor.HasValue
                ? $"{valor:F1} {unidad}"
                : $"-- {unidad}";
        }

        private string Temperatura(float? valor)
        {
            return valor.HasValue && valor.Value > 0
                ? $"{valor:F1} °C"
                : "-- °C";
        }

        private static double? ObtenerNumero(string texto)
        {
            var coincidencia = System.Text.RegularExpressions.Regex.Match(
                texto, @"-?\d+(?:[.,]\d+)?");

            if (!coincidencia.Success)
                return null;

            string numero = coincidencia.Value.Replace(',', '.');

            if (double.TryParse(
                numero,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out double resultado))
            {
                return resultado;
            }

            return null;
        }

        private void RegistrarMuestraDiagnostico(double fps)
        {
            var muestra = new MuestraRendimiento(
                DateTime.Now,
                fps,
                iniciado ? ObtenerNumero(CpuTemp.Text) : null,
                iniciado ? ObtenerNumero(GpuTemp.Text) : null,
                iniciado ? ObtenerNumero(CpuLoad.Text) : null,
                iniciado ? ObtenerNumero(GpuLoad.Text) : null,
                iniciado ? ObtenerNumero(RamLoad.Text) : null
            );

            muestrasDiagnostico.Add(muestra);
        }

    }
}