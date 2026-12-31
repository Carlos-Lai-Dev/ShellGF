using System;
using UnityEngine;

namespace ShellGF.Runtime.Configuration
{
    [Serializable]
    public sealed class ConfigEntry
    {
        [SerializeField] private string name;
        [SerializeField] private TextAsset text;

        public string Name => name;
        public TextAsset Text => text;
    }
}
