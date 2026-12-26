namespace SecretSanta.Desktop;

static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main()
    {
        // To customize application configuration such as set high DPI settings or default font,
        // see https://aka.ms/applicationconfiguration.
        ApplicationConfiguration.Initialize();
        StorageLocation? location = null;
        while (location == null)
        {
            try
            {
                location = new StorageLocation(StorageLocation.DefaultDirectory);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException)
            {
                if (MessageBox.Show($"Cannot open app data: {exception.Message}\n\nCorrect the problem and retry.",
                    "Storage error", MessageBoxButtons.RetryCancel, MessageBoxIcon.Error) != DialogResult.Retry)
                {
                    return;
                }
            }
        }
        using (location)
        {
            Application.Run(new Form1(location));
        }
    }    
}