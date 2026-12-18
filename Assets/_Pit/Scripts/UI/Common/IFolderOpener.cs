namespace Pit.UI.Common
{
    /// <summary>Opens a folder in the system's file browser (the save message's Open folder); a seam, so tests open nothing.</summary>
    public interface IFolderOpener
    {
        void Open(string folder);
    }
}
