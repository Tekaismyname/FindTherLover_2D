using UnityEngine;

namespace FindTheLover.Combat
{
    public enum HarvestToolType
    {
        None,
        Axe,
        Pickaxe,
        Sickle
    }

    /// <summary>
    /// Contract for environmental resources that require specific harvest tools
    /// and reward players with raw crafting materials upon destruction.
    /// Strictly adheres to SOLID Interface Segregation Principle (ISP).
    /// </summary>
    public interface IHarvestable : IDamageable
    {
        // The optimal tool type required to efficiently harvest this node.
        HarvestToolType RequiredTool { get; }

        // Multiplier apllied to damage when struch by the correct tool.
        float ToolEfficiencyMultiplier { get; }

        // Minimum material tier required (0=Wood, 1=Stone, 2=Iron, 3=Obsidian, 4=Adamantite).
        int RequiredToolTier { get; }

        // Triggers resource harvesting with tool verification (legacy overload defaults to Wood tier 0).
        void Harvest(float baseDamage, HarvestToolType usedTool, Vector3 hitPoint);

        // Triggers resource harvesting with strict tool type AND material tier verification.
        void Harvest(float baseDamage, HarvestToolType usedTool, int toolTier, Vector3 hitPoint);
    }
    
}