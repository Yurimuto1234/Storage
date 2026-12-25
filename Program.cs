namespace Storage
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            var database = new Storage.Data.Database();
            database.Initialize();
            var repository = new Storage.Data.WarehouseRepository(database);
            var service = new Storage.Services.WarehouseService(repository);
            Application.Run(new Storage.UI.MainForm(repository, service));
        }
    }
}