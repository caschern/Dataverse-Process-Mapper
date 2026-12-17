using System.Collections.Generic;
using System.Linq;
using DataverseProcessMapper.Models;

namespace DataverseProcessMapper.Exporters
{
    /// <summary>
    /// The order the exports list a container's steps in: the order they run.
    /// A flow's definition keeps its actions in whatever order it was saved —
    /// often "Finally", "Catch", "Try" — so documents that followed it read
    /// backwards. Here a step comes after every sibling it runs after, a chain
    /// of steps is kept together (one parallel branch is finished before the
    /// next is started), and otherwise the definition order is kept.
    /// </summary>
    internal static class StepOrder
    {
        /// <summary>The children of <paramref name="parentId"/> (null = top level), in run order.</summary>
        public static List<ProcessNode> Children(ProcessGraph graph, string parentId)
        {
            var kids = graph.Nodes.Where(n => n.ParentId == parentId).ToList();
            if (kids.Count < 2) return kids;

            var index = new Dictionary<string, int>();
            for (int i = 0; i < kids.Count; i++) index[kids[i].Id] = i;

            var next = new List<int>[kids.Count];
            var waitingOn = new int[kids.Count];
            for (int i = 0; i < kids.Count; i++) next[i] = new List<int>();
            foreach (var e in graph.Edges)
            {
                if (e.IsBack) continue; // a loop back is not an ordering
                int from, to;
                if (!index.TryGetValue(e.FromId, out from) || !index.TryGetValue(e.ToId, out to) || from == to)
                    continue;
                next[from].Add(to);
                waitingOn[to]++;
            }

            // Depth-first over the ready steps: whatever the last step released
            // goes next, lowest definition index first.
            var ready = new Stack<int>();
            for (int i = kids.Count - 1; i >= 0; i--)
                if (waitingOn[i] == 0) ready.Push(i);

            var order = new List<ProcessNode>(kids.Count);
            var placed = new bool[kids.Count];
            while (ready.Count > 0)
            {
                int i = ready.Pop();
                if (placed[i]) continue;
                placed[i] = true;
                order.Add(kids[i]);

                var released = new List<int>();
                foreach (var j in next[i])
                    if (--waitingOn[j] == 0) released.Add(j);
                released.Sort();
                for (int r = released.Count - 1; r >= 0; r--) ready.Push(released[r]);
            }

            // A cycle can't come from a valid definition; never drop a step over one.
            for (int i = 0; i < kids.Count; i++)
                if (!placed[i]) order.Add(kids[i]);
            return order;
        }
    }
}
