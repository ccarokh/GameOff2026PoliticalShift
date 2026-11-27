namespace Savegames
{

    /**
     * SavegameService is an abstract class that provides an interface for managing
     * savegame data. It defines abstract methods for reading, writing, and deleting
     * savegame data, which interact with a storage system. The class enforces a
     * contract through abstract methods, allowing subclasses to implement specific
     * storage logic.
     */
    public abstract class SavegameService
    {
        public abstract void DeleteSavegameData(string filename);

        public abstract string ReadSavegameData(string filename);

        public abstract void WriteSavegameData(string data, string filename);

    }
}