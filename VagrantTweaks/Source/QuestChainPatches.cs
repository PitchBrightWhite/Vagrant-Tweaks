using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace VagrantTweaks
{
    /// <summary>
    /// Vanilla Expanded Framework quest chains: missing icon fix (always on).
    ///
    /// VEF's quest tab patch (MainTabWindow_Quests.DoRow postfix) draws questChainDef.icon next to every quest that
    /// belongs to a chain, without a null check. QuestChainDef only loads an icon when its iconPath is set, and
    /// "The Ancient Lab" (Vanilla Quests Expanded - Ancients) and "The Drone Factory" (Vanilla Quests Expanded - Drone
    /// Factory) have none, so the Quests tab logs "null texture passed to GUI.DrawTexture" every frame it shows them.
    ///
    /// Fix: any quest chain left without an icon gets the shared quest chain icon the other Vanilla Quests Expanded
    /// chains use (UI/QuestChainIcon), or a transparent one if no loaded mod provides it.
    /// </summary>
    public static class QuestChainPatches
    {
        public const string SharedIconPath = "UI/QuestChainIcon";

        public static bool Present { get; private set; }
        public static readonly List<string> FixedChains = new List<string>();

        public static void Init(Harmony harmony)
        {
            Type chainType = AccessTools.TypeByName("VEF.Storyteller.QuestChainDef");
            if (chainType == null) return;
            Present = true;

            FieldInfo icon = AccessTools.Field(chainType, "icon");
            if (icon == null || icon.FieldType != typeof(Texture2D))
            {
                Log.Warning("[Vagrant Tweaks] VEF QuestChainDef changed. Quest chain icon fix skipped.");
                return;
            }

            Texture2D fallback = null;
            foreach (Def def in GenDefDatabase.GetAllDefsInDatabaseForDef(chainType))
            {
                if (icon.GetValue(def) != null) continue;
                if (fallback == null)
                    fallback = ContentFinder<Texture2D>.Get(SharedIconPath, false) ?? BaseContent.ClearTex;
                icon.SetValue(def, fallback);
                FixedChains.Add(def.LabelCap);
            }
        }
    }
}
