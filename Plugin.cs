using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.Injection;
using Assets.Scripts.Menu.Shop;
using Assets.Scripts.Inventory__Items__Pickups.Stats;

namespace StatModMod
{
    [BepInPlugin(GUID, MODNAME, VERSION)]
    public class Plugin : BasePlugin
    {
        public const string
            MODNAME = "StatMod",
            AUTHOR = "anro",
            GUID = AUTHOR + "_" + MODNAME,
            VERSION = "1.0.2";

        private static ManualLogSource log;

        public Plugin()
        {
            log = Log;
        }

        public override void Load()
        {
            log.LogInfo($"Loading {MODNAME} v{VERSION} by {AUTHOR}");

            ClassInjector.RegisterTypeInIl2Cpp<StatModUI>();
            AddComponent<StatModUI>();

            log.LogInfo($"{MODNAME} loaded! Press F4 to open stat modifier menu.");
        }

        public class StatModUI : MonoBehaviour
        {
            private static bool showMenu = false;
            private static Vector2 scrollPosition = Vector2.zero;
            private static Rect windowRect = new Rect(50, 50, 900, 700);
            private static string searchText = "";

            private static Texture2D backgroundTexture;
            private static GUIStyle windowStyle;
            private static GUIStyle labelStyle;
            private static GUIStyle buttonStyle;
            private static GUIStyle headerStyle;
            private static GUIStyle searchBoxStyle;
            private static bool stylesInitialized = false;

            private static Dictionary<EStat, float> modAppliedTotals = new Dictionary<EStat, float>();
            private static EStat[] allStats;
            private static EStat[] playerStats;
            private static string[] statNames;

            public StatModUI(IntPtr ptr) : base(ptr) { }

            private void Start()
            {
                GameObject.DontDestroyOnLoad(this.gameObject);
                allStats = (EStat[])Enum.GetValues(typeof(EStat));
                statNames = Enum.GetNames(typeof(EStat));

                // Filter to player-only stats (exclude enemy/difficulty/unused stats)
                var filteredStats = allStats.Where(stat => !IsExcludedStat(stat)).ToList();

                // Sort by category
                playerStats = filteredStats.OrderBy(stat => GetStatCategory(stat))
                                          .ThenBy(stat => statNames[(int)stat])
                                          .ToArray();

                log.LogInfo("StatMod UI initialized!");
            }

            private enum StatCategory
            {
                Offensive,
                Defensive,
                Movement,
                Utility,
                Misc
            }

            private static StatCategory GetStatCategory(EStat stat)
            {
                switch (stat)
                {
                    // Offensive
                    case EStat.DamageMultiplier:
                    case EStat.AttackSpeed:
                    case EStat.CritChance:
                    case EStat.CritDamage:
                    case EStat.Projectiles:
                    case EStat.ProjectileSpeedMultiplier:
                    case EStat.ProjectileBounces:
                    case EStat.Lifesteal:
                    case EStat.EliteDamageMultiplier:
                    case EStat.KnockbackMultiplier:
                    case EStat.FireDamage:
                    case EStat.IceDamage:
                    case EStat.LightningDamage:
                    case EStat.PoisonDamageMultiplier:
                    case EStat.BurnChance:
                    case EStat.FreezeChance:
                    case EStat.SizeMultiplier:
                    case EStat.DurationMultiplier:
                    case EStat.EffectDurationMultiplier:
                    case EStat.WeaponBurstCooldown:
                        return StatCategory.Offensive;

                    // Defensive
                    case EStat.MaxHealth:
                    case EStat.HealthRegen:
                    case EStat.Shield:
                    case EStat.Armor:
                    case EStat.Thorns:
                    case EStat.Evasion:
                    case EStat.DamageReductionMultiplier:
                    case EStat.DamageCooldownMultiplier:
                    case EStat.Overheal:
                    case EStat.HealingMultiplier:
                        return StatCategory.Defensive;

                    // Movement
                    case EStat.MoveSpeedMultiplier:
                    case EStat.JumpHeight:
                    case EStat.ExtraJumps:
                    case EStat.FallDamageReduction:
                    case EStat.Slam:
                        return StatCategory.Movement;

                    // Utility
                    case EStat.PickupRange:
                    case EStat.Luck:
                    case EStat.XpIncreaseMultiplier:
                    case EStat.GoldIncreaseMultiplier:
                    case EStat.ChestIncreaseMultiplier:
                    case EStat.ChestPriceMultiplier:
                    case EStat.ShopPriceReduction:
                    case EStat.SilverIncreaseMultiplier:
                    case EStat.PowerupBoostMultiplier:
                    case EStat.PowerupChance:
                        return StatCategory.Utility;

                    // Misc
                    default:
                        return StatCategory.Misc;
                }
            }

            private static Color GetCategoryColor(StatCategory category)
            {
                switch (category)
                {
                    case StatCategory.Offensive:
                        return new Color(1.0f, 0.4f, 0.4f); // Red
                    case StatCategory.Defensive:
                        return new Color(0.4f, 0.7f, 1.0f); // Blue
                    case StatCategory.Movement:
                        return new Color(0.4f, 1.0f, 0.5f); // Green
                    case StatCategory.Utility:
                        return new Color(1.0f, 0.9f, 0.3f); // Yellow
                    case StatCategory.Misc:
                        return new Color(0.9f, 0.6f, 1.0f); // Purple
                    default:
                        return Color.white;
                }
            }

            private static bool IsExcludedStat(EStat stat)
            {
                // Exclude enemy-related stats, difficulty modifiers, and unused stats
                switch (stat)
                {
                    case EStat.Unused0:
                    case EStat.Difficulty:
                    case EStat.EliteSpawnIncrease:
                    case EStat.EnemyAmountMultiplier:
                    case EStat.EnemySizeMultiplier:
                    case EStat.EnemySpeedMultiplier:
                    case EStat.EnemyHpMultiplier:
                    case EStat.EnemyDamageMultiplier:
                    case EStat.EnemyScalingMultiplier:
                        return true;
                    default:
                        return false;
                }
            }

            private void Update()
            {
                if (Input.GetKeyDown(KeyCode.F4))
                {
                    showMenu = !showMenu;
                    if (showMenu)
                    {
                        searchText = "";
                    }
                    log.LogInfo($"Stat mod menu {(showMenu ? "opened" : "closed")}");
                }

                if (showMenu)
                {
                    HandleSearchInput();
                }
            }

            private void OnGUI()
            {
                if (!showMenu) return;

                var gameManager = GameManager.Instance;
                if (gameManager == null) return;

                var playerInventory = gameManager.GetPlayerInventory();
                if (playerInventory == null) return;

                if (stylesInitialized && backgroundTexture == null)
                {
                    stylesInitialized = false;
                }

                if (!stylesInitialized)
                {
                    InitializeStyles();
                }

                try
                {
                    windowRect = GUI.Window(54321, windowRect, (GUI.WindowFunction)DrawWindow, "Stat Modifier v1.0.2 - Press F4 to close", windowStyle);
                }
                catch (Exception ex)
                {
                    log.LogError($"GUI.Window failed: {ex.Message}");
                }
            }

            private static void HandleSearchInput()
            {
                foreach (char c in Input.inputString)
                {
                    if (c == '\b')
                    {
                        if (searchText.Length > 0)
                        {
                            searchText = searchText.Substring(0, searchText.Length - 1);
                        }
                    }
                    else if (c == '\n' || c == '\r')
                    {
                    }
                    else if (char.IsLetterOrDigit(c) || c == ' ')
                    {
                        searchText += c;
                    }
                }
            }

            private static void InitializeStyles()
            {
                backgroundTexture = new Texture2D(1, 1);
                backgroundTexture.SetPixel(0, 0, new Color(0.15f, 0.15f, 0.15f, 0.95f));
                backgroundTexture.Apply();

                windowStyle = new GUIStyle(GUI.skin.window);
                windowStyle.normal.background = backgroundTexture;
                windowStyle.onNormal.background = backgroundTexture;
                windowStyle.normal.textColor = Color.white;
                windowStyle.fontSize = 14;

                labelStyle = new GUIStyle(GUI.skin.label);
                labelStyle.normal.textColor = Color.white;
                labelStyle.fontSize = 12;

                buttonStyle = new GUIStyle(GUI.skin.button);
                buttonStyle.normal.textColor = Color.white;
                buttonStyle.fontSize = 11;

                headerStyle = new GUIStyle(GUI.skin.label);
                headerStyle.normal.textColor = Color.yellow;
                headerStyle.fontSize = 13;
                headerStyle.fontStyle = FontStyle.Bold;

                searchBoxStyle = new GUIStyle(GUI.skin.box);
                searchBoxStyle.normal.textColor = Color.white;
                searchBoxStyle.fontSize = 13;

                stylesInitialized = true;
            }

            private static void DrawWindow(int windowID)
            {
                try
                {
                    GUI.DragWindow(new Rect(0, 0, 10000, 20));

                    int yOffset = 25;

                    GUI.Label(new Rect(10, yOffset, 100, 25), "Search:", labelStyle);
                    GUI.Box(new Rect(75, yOffset, 640, 25), "");
                    string displayText = string.IsNullOrEmpty(searchText) ? "Type to search..." : searchText;
                    Color textColor = string.IsNullOrEmpty(searchText) ? new Color(0.6f, 0.6f, 0.6f) : Color.white;
                    var searchTextStyle = new GUIStyle(labelStyle);
                    searchTextStyle.normal.textColor = textColor;
                    GUI.Label(new Rect(80, yOffset + 1, 630, 23), displayText + "_", searchTextStyle);

                    if (GUI.Button(new Rect(725, yOffset, 80, 25), "Clear", buttonStyle))
                    {
                        searchText = "";
                    }

                    if (GUI.Button(new Rect(815, yOffset, 75, 25), "Reset All", buttonStyle))
                    {
                        ResetAllModStats();
                    }

                    yOffset += 30;

                    var filteredStats = GetFilteredStats();
                    string limitNote = " (Note: Some stats like XP may be capped by the game)";
                    GUI.Label(new Rect(10, yOffset, 880, 20), $"Found {filteredStats.Length} of {playerStats.Length} player stats{limitNote}", labelStyle);
                    yOffset += 22;

                    GUI.Box(new Rect(10, yOffset, 880, 2), "");
                    yOffset += 5;

                    // Calculate scroll content height (stats + category headers)
                    int contentHeight = CalculateScrollContentHeight(filteredStats);
                    Rect scrollViewRect = new Rect(10, yOffset, 880, 590);
                    Rect scrollContentRect = new Rect(0, 0, 860, contentHeight);

                    scrollPosition = GUI.BeginScrollView(scrollViewRect, scrollPosition, scrollContentRect, false, true);

                    int yPos = 0;
                    StatCategory? lastCategory = null;
                    int rowIndex = 0;

                    for (int i = 0; i < filteredStats.Length; i++)
                    {
                        StatCategory currentCategory = GetStatCategory(filteredStats[i]);

                        // Draw category header when category changes
                        if (lastCategory == null || lastCategory != currentCategory)
                        {
                            DrawCategoryHeader(currentCategory, yPos);
                            yPos += 28;
                            lastCategory = currentCategory;
                            rowIndex = 0; // Reset row index for alternating colors
                        }

                        DrawStatRow(filteredStats[i], rowIndex, yPos, currentCategory);
                        yPos += 32;
                        rowIndex++;
                    }

                    GUI.EndScrollView();
                }
                catch (Exception ex)
                {
                    log.LogError($"DrawWindow error: {ex.Message}");
                }
            }

            private static int CalculateScrollContentHeight(EStat[] stats)
            {
                if (stats.Length == 0) return 0;

                int height = 0;
                StatCategory? lastCategory = null;

                foreach (var stat in stats)
                {
                    StatCategory currentCategory = GetStatCategory(stat);
                    if (lastCategory == null || lastCategory != currentCategory)
                    {
                        height += 28; // Category header height
                        lastCategory = currentCategory;
                    }
                    height += 32; // Stat row height
                }

                return height;
            }

            private static void DrawCategoryHeader(StatCategory category, int yPos)
            {
                Color categoryColor = GetCategoryColor(category);
                var categoryHeaderStyle = new GUIStyle(headerStyle);
                categoryHeaderStyle.normal.textColor = categoryColor;

                string categoryIcon = "";
                switch (category)
                {
                    case StatCategory.Offensive: categoryIcon = "⚔️"; break;
                    case StatCategory.Defensive: categoryIcon = "🛡️"; break;
                    case StatCategory.Movement: categoryIcon = "👟"; break;
                    case StatCategory.Utility: categoryIcon = "🎒"; break;
                    case StatCategory.Misc: categoryIcon = "✨"; break;
                }

                GUI.Box(new Rect(0, yPos, 860, 26), "", GUI.skin.box);
                GUI.Label(new Rect(10, yPos + 3, 840, 22), $"{categoryIcon} {category.ToString()}", categoryHeaderStyle);
            }

            private static void DrawStatRow(EStat stat, int index, int yPos, StatCategory category)
            {
                try
                {
                    var gameManager = GameManager.Instance;
                    if (gameManager == null) return;

                    var playerInventory = gameManager.GetPlayerInventory();
                    if (playerInventory == null) return;

                    var playerStats = playerInventory.playerStats;
                    if (playerStats == null) return;

                    if (index % 2 == 0)
                    {
                        GUI.Box(new Rect(0, yPos, 860, 30), "", GUI.skin.box);
                    }

                    string statName = FormatStatName(statNames[(int)stat]);
                    float currentValue = playerStats.GetStat(stat);

                    // Color code stat name by category
                    var statNameStyle = new GUIStyle(labelStyle);
                    statNameStyle.normal.textColor = GetCategoryColor(category);

                    GUI.Label(new Rect(10, yPos + 5, 200, 25), statName, statNameStyle);
                    GUI.Label(new Rect(220, yPos + 5, 100, 25), $"Current: {currentValue:F2}", labelStyle);

                    var buttons = GetButtonsForStat(stat);
                    int xOffset = 330;
                    foreach (var btn in buttons)
                    {
                        if (GUI.Button(new Rect(xOffset, yPos + 3, 70, 24), btn.label, buttonStyle))
                        {
                            ModifyStat(stat, btn.value, playerInventory);
                        }
                        xOffset += 75;
                    }

                    if (GUI.Button(new Rect(780, yPos + 3, 70, 24), "Reset", buttonStyle))
                    {
                        ResetStat(stat, playerInventory);
                    }
                }
                catch (Exception ex)
                {
                    log.LogError($"DrawStatRow error: {ex.Message}");
                }
            }

            private static string FormatStatName(string name)
            {
                if (string.IsNullOrEmpty(name)) return name;

                var result = System.Text.RegularExpressions.Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
                result = System.Text.RegularExpressions.Regex.Replace(result, "([A-Z]+)([A-Z][a-z])", "$1 $2");
                return result;
            }

            private static List<ButtonInfo> GetButtonsForStat(EStat stat)
            {
                var buttons = new List<ButtonInfo>();

                switch (stat)
                {
                    case EStat.CritChance:
                    case EStat.Evasion:
                    case EStat.BurnChance:
                    case EStat.FreezeChance:
                    case EStat.PowerupChance:
                    case EStat.Luck:
                        buttons.Add(new ButtonInfo("+10%", 0.1f));
                        buttons.Add(new ButtonInfo("+25%", 0.25f));
                        buttons.Add(new ButtonInfo("+50%", 0.5f));
                        buttons.Add(new ButtonInfo("+100%", 1.0f));
                        break;

                    case EStat.ExtraJumps:
                    case EStat.Projectiles:
                    case EStat.ProjectileBounces:
                        buttons.Add(new ButtonInfo("+1", 1f));
                        buttons.Add(new ButtonInfo("+2", 2f));
                        buttons.Add(new ButtonInfo("+5", 5f));
                        buttons.Add(new ButtonInfo("+10", 10f));
                        break;

                    case EStat.JumpHeight:
                    case EStat.PickupRange:
                    case EStat.Slam:
                        buttons.Add(new ButtonInfo("+1", 1f));
                        buttons.Add(new ButtonInfo("+5", 5f));
                        buttons.Add(new ButtonInfo("+10", 10f));
                        buttons.Add(new ButtonInfo("+25", 25f));
                        break;

                    case EStat.MaxHealth:
                    case EStat.Shield:
                    case EStat.Overheal:
                        buttons.Add(new ButtonInfo("+50", 50f));
                        buttons.Add(new ButtonInfo("+100", 100f));
                        buttons.Add(new ButtonInfo("+250", 250f));
                        buttons.Add(new ButtonInfo("+500", 500f));
                        break;

                    case EStat.DamageMultiplier:
                    case EStat.MoveSpeedMultiplier:
                    case EStat.SizeMultiplier:
                    case EStat.DurationMultiplier:
                    case EStat.ProjectileSpeedMultiplier:
                    case EStat.EffectDurationMultiplier:
                    case EStat.EliteDamageMultiplier:
                    case EStat.KnockbackMultiplier:
                    case EStat.GoldIncreaseMultiplier:
                    case EStat.XpIncreaseMultiplier:
                    case EStat.ChestIncreaseMultiplier:
                    case EStat.ChestPriceMultiplier:
                    case EStat.PowerupBoostMultiplier:
                    case EStat.HealingMultiplier:
                    case EStat.SilverIncreaseMultiplier:
                    case EStat.EnemyAmountMultiplier:
                    case EStat.EnemySizeMultiplier:
                    case EStat.EnemySpeedMultiplier:
                    case EStat.EnemyHpMultiplier:
                    case EStat.EnemyDamageMultiplier:
                    case EStat.EnemyScalingMultiplier:
                    case EStat.DamageReductionMultiplier:
                    case EStat.DamageCooldownMultiplier:
                    case EStat.PoisonDamageMultiplier:
                        buttons.Add(new ButtonInfo("+0.1x", 0.1f));
                        buttons.Add(new ButtonInfo("+0.5x", 0.5f));
                        buttons.Add(new ButtonInfo("+1.0x", 1.0f));
                        buttons.Add(new ButtonInfo("+2.0x", 2.0f));
                        break;

                    case EStat.AttackSpeed:
                    case EStat.HealthRegen:
                    case EStat.Lifesteal:
                    case EStat.CritDamage:
                    case EStat.FireDamage:
                    case EStat.IceDamage:
                    case EStat.LightningDamage:
                    case EStat.Armor:
                    case EStat.Thorns:
                    case EStat.FallDamageReduction:
                    case EStat.ShopPriceReduction:
                    case EStat.Holiness:
                    case EStat.Wickedness:
                    case EStat.Difficulty:
                    case EStat.EliteSpawnIncrease:
                    case EStat.WeaponBurstCooldown:
                    case EStat.Evolve:
                        buttons.Add(new ButtonInfo("+1", 1f));
                        buttons.Add(new ButtonInfo("+5", 5f));
                        buttons.Add(new ButtonInfo("+10", 10f));
                        buttons.Add(new ButtonInfo("+25", 25f));
                        break;

                    default:
                        buttons.Add(new ButtonInfo("+1", 1f));
                        buttons.Add(new ButtonInfo("+5", 5f));
                        buttons.Add(new ButtonInfo("+10", 10f));
                        buttons.Add(new ButtonInfo("+25", 25f));
                        break;
                }

                return buttons;
            }

            private static void ModifyStat(EStat stat, float value, PlayerInventory playerInventory)
            {
                try
                {
                    var statInventory = playerInventory.statInventory;
                    if (statInventory == null) return;

                    var statModifier = new StatModifier();
                    statModifier.stat = stat;
                    statModifier.modifyType = EStatModifyType.Flat;
                    statModifier.modification = value;

                    // Track cumulative total separately
                    if (modAppliedTotals.ContainsKey(stat))
                    {
                        modAppliedTotals[stat] += value;
                    }
                    else
                    {
                        modAppliedTotals[stat] = value;
                    }

                    statInventory.ChangeStat(statModifier, true, 0f, false);
                    log.LogInfo($"Modified {stat} by +{value} (total mod: {modAppliedTotals[stat]})");
                }
                catch (Exception ex)
                {
                    log.LogError($"Failed to modify stat {stat}: {ex.Message}");
                }
            }

            private static void ResetStat(EStat stat, PlayerInventory playerInventory)
            {
                try
                {
                    if (!modAppliedTotals.ContainsKey(stat))
                    {
                        log.LogInfo($"No mod changes to reset for {stat}");
                        return;
                    }

                    var statInventory = playerInventory.statInventory;
                    if (statInventory == null) return;

                    float totalModification = modAppliedTotals[stat];
                    var reverseModifier = new StatModifier();
                    reverseModifier.stat = stat;
                    reverseModifier.modifyType = EStatModifyType.Flat;
                    reverseModifier.modification = -totalModification;

                    statInventory.ChangeStat(reverseModifier, true, 0f, false);
                    modAppliedTotals.Remove(stat);
                    log.LogInfo($"Reset {stat} (removed total modification of {totalModification})");
                }
                catch (Exception ex)
                {
                    log.LogError($"Failed to reset stat {stat}: {ex.Message}");
                }
            }

            private static void ResetAllModStats()
            {
                try
                {
                    var gameManager = GameManager.Instance;
                    if (gameManager == null) return;

                    var playerInventory = gameManager.GetPlayerInventory();
                    if (playerInventory == null) return;

                    var statsToReset = modAppliedTotals.Keys.ToList();
                    foreach (var stat in statsToReset)
                    {
                        ResetStat(stat, playerInventory);
                    }

                    log.LogInfo("Reset all mod-applied stats");
                }
                catch (Exception ex)
                {
                    log.LogError($"Failed to reset all stats: {ex.Message}");
                }
            }

            private static EStat[] GetFilteredStats()
            {
                if (string.IsNullOrEmpty(searchText))
                {
                    return playerStats;
                }

                return playerStats.Where(stat =>
                {
                    int index = Array.IndexOf(allStats, stat);
                    return statNames[index].ToLower().Contains(searchText.ToLower());
                }).ToArray();
            }

            private class ButtonInfo
            {
                public string label;
                public float value;

                public ButtonInfo(string label, float value)
                {
                    this.label = label;
                    this.value = value;
                }
            }
        }
    }
}
