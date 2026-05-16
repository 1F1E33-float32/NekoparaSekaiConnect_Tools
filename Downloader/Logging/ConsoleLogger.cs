using Downloader.Logging.Interfaces;

namespace Downloader.Logging
{
    internal sealed class ConsoleLogger : ILogger
    {
        public void Info(string message)
        {
            Console.WriteLine(message);
        }

        public void Warning(string message)
        {
            Console.WriteLine($"Warning: {message}");
        }

        public void Error(string message)
        {
            Console.Error.WriteLine($"Error: {message}");
        }

        public void EmptyLine()
        {
            Console.WriteLine();
        }
    }
}
