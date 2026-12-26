namespace ShellGF.Runtime.Saving
{
    /// <summary>存档字节持久化后端接口：隔离文件系统、WebGL PlayerPrefs 或平台云存档差异。</summary>
    public interface ISaveStorage
    {
        bool Exists();
        bool HasBackup();
        byte[] Read();
        byte[] ReadBackup();
        void Write(byte[] bytes, bool rotateBackup);
        void RestoreFromBackup(byte[] backupBytes);
        void QuarantineMain(string tag);
    }
}
