namespace FirmaRadar.Services
{
    /// <summary>App_Data: veritabanı, yedekler, gizli ayarlar, şifreleme anahtarları ve kurulum kodu. Yayın bu klasöre dokunmaz.</summary>
    public class AppPaths
    {
        public AppPaths(string root)
        {
            Root = root;
            KeysDirectory = Path.Combine(root, "anahtarlar");
            DatabaseFile = Path.Combine(root, "firmaradar.db");
            BackupDirectory = Path.Combine(root, "yedekler");
            SettingsFile = Path.Combine(root, "ayarlar.json");
            SetupCodeFile = Path.Combine(root, "kurulum-kodu.txt");
        }

        public string Root { get; }
        public string KeysDirectory { get; }
        public string DatabaseFile { get; }
        public string BackupDirectory { get; }
        public string SettingsFile { get; }
        public string SetupCodeFile { get; }

        public void EnsureWritable()
        {
            Directory.CreateDirectory(KeysDirectory);
            var probe = Path.Combine(Root, "yazma-denemesi.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
        }
    }
}
