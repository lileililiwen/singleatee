namespace SoloEats.Domain;

public enum DietMode
{
    Standard = 0,
    Mediterranean = 1,
    Keto = 2,
    Vegetarian = 3,
    Vegan = 4,
    GlutenFree = 5,
    LowFodmap = 6
}

public enum IngredientCategory
{
    Meat = 0,
    Staple = 1,
    Vegetable = 2,
    Fruit = 3,
    Dairy = 4,
    Fat = 5,
    Spice = 6,
    Seasoning = 7,
    Sweetener = 8,
    Additive = 9
}

public enum RuleKind
{
    Blacklist = 0,
    Whitelist = 1,
    Limit = 2
}

public enum FodmapRating
{
    Unknown = 0,
    Low = 1,
    Medium = 2,
    High = 3
}

public enum VerdictType
{
    Compliant = 0,
    MinorConflict = 1,
    NonCompliant = 2
}

public enum MacroRangeStatus
{
    Inside = 0,
    Near = 1,
    Outside = 2
}

/// <summary>
/// How an ingredient scales with serving count. Seasonings/salt/sugar scale
/// sub-linearly (power curve) to preserve flavor; everything else scales linearly.
/// </summary>
public enum ScalingClass
{
    Linear = 0,
    NonLinear = 1
}
