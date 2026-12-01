using System;
using System.Collections.Generic;

using UnityEngine;

/// <summary>
/// The skill tree as data: branches of nodes, each node an ability on a grid cell
/// (row, column) with the abilities that have to be learned first. One asset for the whole game.
/// </summary>
[CreateAssetMenu(fileName = "SkillTree", menuName = "Scriptable Objects/SkillTree")]
public class SkillTreeDefinition : ScriptableObject {
    public List<SkillBranch> branches = new List<SkillBranch>();

    [Tooltip("Learned for free at the start of every run (Brace). They need no skill point.")]
    public List<AbilityDefinition> startAbilities = new List<AbilityDefinition>();

    /// <summary>Every node of every branch, in branch order.</summary>
    public IEnumerable<SkillNode> AllNodes() {
        foreach (SkillBranch branch in branches) {
            foreach (SkillNode node in branch.nodes) {
                yield return node;
            }
        }
    }

    /// <summary>The node of an ability, or null if the tree does not contain it.</summary>
    public SkillNode FindNode(AbilityDefinition ability) {
        if (ability == null) {
            return null;
        }
        foreach (SkillNode node in AllNodes()) {
            if (node.ability == ability) {
                return node;
            }
        }
        return null;
    }

    /// <summary>The ability with this id (nodes and start abilities), or null. The run stores ids, not references.</summary>
    public AbilityDefinition FindAbility(string id) {
        if (string.IsNullOrEmpty(id)) {
            return null;
        }
        foreach (SkillNode node in AllNodes()) {
            if (node.ability != null && node.ability.id == id) {
                return node.ability;
            }
        }
        foreach (AbilityDefinition ability in startAbilities) {
            if (ability != null && ability.id == id) {
                return ability;
            }
        }
        return null;
    }

    /// <summary>
    /// Collects what is wrong with the tree: empty slots, missing or doubled ids, two nodes on one cell,
    /// requirements outside the tree, cycles, start abilities that are not part of it.
    /// </summary>
    /// <returns>True if nothing is wrong</returns>
    public bool Validate(List<string> problems) {
        int before = problems.Count;
        HashSet<string> ids = new HashSet<string>();
        HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        List<SkillNode> nodes = new List<SkillNode>(AllNodes());
        foreach (SkillNode node in nodes) {
            if (node.ability == null) {
                problems.Add("A node has no ability.");
                continue;
            }
            if (string.IsNullOrEmpty(node.ability.id)) {
                problems.Add(node.ability.name + " has no id.");
            } else if (!ids.Add(node.ability.id)) {
                problems.Add("Id '" + node.ability.id + "' is used twice.");
            }
            if (!cells.Add(new Vector2Int(node.column, node.row))) {
                problems.Add(node.ability.name + " shares row " + node.row + ", column " + node.column + " with another node.");
            }
            foreach (AbilityDefinition required in node.requires) {
                if (required == null || FindNode(required) == null) {
                    problems.Add(node.ability.name + " requires an ability that is not in the tree.");
                }
            }
        }
        foreach (SkillNode node in nodes) {
            if (node.ability != null && IsOnCycle(node, node, new HashSet<SkillNode>())) {
                problems.Add(node.ability.name + " is part of a requirement cycle.");
            }
        }
        foreach (AbilityDefinition start in startAbilities) {
            if (start == null || FindNode(start) == null) {
                problems.Add("A start ability is not in the tree.");
            }
        }
        return problems.Count == before;
    }

    // Follows the requirements from `current`; a way back to `origin` is a cycle.
    private bool IsOnCycle(SkillNode origin, SkillNode current, HashSet<SkillNode> seen) {
        foreach (AbilityDefinition required in current.requires) {
            SkillNode next = FindNode(required);
            if (next == null) {
                continue;
            }
            if (next == origin) {
                return true;
            }
            if (seen.Add(next) && IsOnCycle(origin, next, seen)) {
                return true;
            }
        }
        return false;
    }

    private void OnValidate() {
        List<string> problems = new List<string>();
        if (!Validate(problems)) {
            Debug.LogWarning("SkillTree '" + name + "': " + string.Join(" ", problems), this);
        }
    }
}

/// <summary>A column of the tree window with its own title (Office Drill, Ash and Lint).</summary>
[Serializable]
public class SkillBranch {
    public string name;
    public List<SkillNode> nodes = new List<SkillNode>();
}

/// <summary>One cell of the tree: an ability, its place in the window and what has to be learned before it.</summary>
[Serializable]
public class SkillNode {
    public AbilityDefinition ability;
    /// <summary>Row from the top, 0 = first row.</summary>
    public int row;
    /// <summary>Column inside the whole window, 0 = leftmost.</summary>
    public int column;
    [Tooltip("All of these have to be learned first.")]
    public List<AbilityDefinition> requires = new List<AbilityDefinition>();
}
