using System;
using UnityEngine;

namespace ShellGF.Runtime.Localization
{
    [Serializable]
    public sealed class LocalizationTextEntry
    {
        [SerializeField] private string key;
        [SerializeField] private string text;

        public string Key => key;
        public string Text => text;

        public LocalizationTextEntry(string key, string text)
        {
            this.key = key;
            this.text = text;
        }
    }
}
