namespace Downloader.Logging.Interfaces
{
    internal interface ILogger
    {
        void Info(string message);

        void Warning(string message);

        void Error(string message);

        void EmptyLine();
    }
}
