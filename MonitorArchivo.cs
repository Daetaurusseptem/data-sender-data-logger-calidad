using System;
using System.Collections.Concurrent;
using System.IO;
using NLog;

namespace DataSender
{
    /// <summary>
    /// Monitorea cambios en un archivo usando FileSystemWatcher.
    /// Equivalente a la clase MonitorArchivo con chokidar del script Node.js.
    /// </summary>
    public class MonitorArchivo : IDisposable
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private readonly FileSystemWatcher _watcher;
        private readonly ConcurrentQueue<string> _eventQueue;
        private DateTime _lastEventTime = DateTime.MinValue;

        public MonitorArchivo(string filePath, ConcurrentQueue<string> eventQueue)
        {
            _eventQueue = eventQueue;

            var fullPath = Path.GetFullPath(filePath);
            var directory = Path.GetDirectoryName(fullPath);
            var fileName = Path.GetFileName(fullPath);

            if (string.IsNullOrEmpty(directory))
            {
                directory = Directory.GetCurrentDirectory();
            }

            _watcher = new FileSystemWatcher
            {
                Path = directory,
                Filter = fileName,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };

            _watcher.Changed += OnChanged;
            _watcher.Error += OnError;

            Logger.Info($"Monitoreando cambios en: {fullPath}");
        }

        private void OnChanged(object sender, FileSystemEventArgs e)
        {
            // FileSystemWatcher en Windows puede disparar eventos duplicados.
            // Aplicamos un debounce de 500ms para filtrarlos.
            var now = DateTime.UtcNow;
            if ((now - _lastEventTime).TotalMilliseconds < 500)
            {
                return;
            }
            _lastEventTime = now;

            _eventQueue.Enqueue(e.FullPath);
        }

        private void OnError(object sender, ErrorEventArgs e)
        {
            Logger.Error("Watcher error: " + e.GetException().Message);
        }

        public void Dispose()
        {
            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Dispose();
            }
        }
    }
}
