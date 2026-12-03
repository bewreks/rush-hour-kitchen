using System;
using System.IO;
using System.Text;

namespace RHK.Persistence
{
    /// <summary>Editor/native backing. Temporary file and target share a filesystem for atomic replacement.</summary>
    public sealed class FileCampaignTextStorage : ICampaignTextStorage
    {
        private readonly string directory;
        public FileCampaignTextStorage(string directory)
        { this.directory = Path.GetFullPath(directory ?? throw new ArgumentNullException(nameof(directory))); }
        private string Resolve(string key)
        {
            if (key != "primary" && key != "backup") throw new ArgumentException("Unknown campaign storage key.", nameof(key));
            return Path.Combine(directory, key + ".json");
        }
        public string Read(string key)
        {
            string path = Resolve(key);
            try { return File.ReadAllText(path, Encoding.UTF8); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }
        public void Write(string key, string value)
        {
            string path = Resolve(key);
            if (value == null) throw new ArgumentNullException(nameof(value));
            Directory.CreateDirectory(directory);
            string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(value);
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
