namespace ShellGF.Runtime.Settings
{
    /// <summary>用户设置 JSON 持久化后端接口：隔离文件系统、WebGL PlayerPrefs 或平台云存储差异。</summary>
    public interface ISettingsStorage
    {
        /// <summary>读取已保存的设置 JSON；无记录时返回 null。</summary>
        string Read();

        /// <summary>写入设置 JSON。</summary>
        void Write(string json);
    }
}
