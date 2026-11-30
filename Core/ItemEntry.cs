using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using HarmonyLib;
using Teran;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LostCastleDebug
{

    internal sealed class ItemEntry
    {
        internal readonly string Name;
        internal readonly string Label;
        internal readonly ItemInfo Info;

        internal ItemEntry(string name, string label, ItemInfo info)
        {
            Name = name;
            Label = label;
            Info = info;
        }
    }

}
