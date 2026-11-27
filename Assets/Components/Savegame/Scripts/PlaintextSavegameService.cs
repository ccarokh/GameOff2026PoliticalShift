using System.IO;

namespace Savegames
{
    /**
     * The PlaintextSavegameService class provides functionality for managing savegame
     * data using plaintext files. It interacts with the file system to read, write,
     * and delete savegame files while ensuring consistent file extensions and
     * directory structure. It enforces a .json file extension and automatically
     * creates necessary directories when saving data.
     */
    public class PlaintextSavegameService : SavegameService
    {
        private static string s_FileExtension = ".json";

        public override void DeleteSavegameData(string filename)
        {
            string filePath = EnsureFileExtension(filename);

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
            else
            {
                throw new FileNotFoundException($"Savegame file not found: {filePath}");
            }
        }

        public override string ReadSavegameData(string filename)
        {
            string filePath = EnsureFileExtension(filename);

            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"Savegame file not found: {filePath}");
            }

            return File.ReadAllText(filePath);
        }

        public override void WriteSavegameData(string data, string filename)
        {
            string filePath = EnsureFileExtension(filename);

            string directory = Path.GetDirectoryName(filePath);

            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(filePath, data);
        }

        private string EnsureFileExtension(string filename)
        {
            if (!filename.EndsWith(s_FileExtension))
            {
                return filename + s_FileExtension;
            }
            return filename;
        }
    }
}