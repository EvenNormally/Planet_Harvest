using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Where keyboard and gamepad go from a control (ENTSCHEIDUNGEN.md #602), pure. Unity's automatic navigation takes the
    /// control that lies best in the pressed direction and so jumps over rows whose controls stand to the side. A window
    /// is read in rows instead: left and right stay in the row, up and down go to the next row and there to the control
    /// that stands above or below. No row is skipped, so every control of a window can be reached.
    /// </summary>
    public static class CasingNav
    {
        public const int Up = 0, Down = 1, Left = 2, Right = 3;

        /// <summary>Two controls stand in one row when they share at least half the height of the lower one.</summary>
        public static bool SameRow(Rect a, Rect b)
        {
            float shared = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return shared >= Mathf.Min(a.height, b.height) * .5f;
        }

        /// <summary>
        /// Index of the control to go to from <paramref name="from"/> in <paramref name="direction"/>, or -1 when nothing
        /// lies that way. <paramref name="rects"/> share one space with y pointing up.
        /// </summary>
        public static int Next(IReadOnlyList<Rect> rects, int count, int from, int direction)
        {
            if (from < 0 || from >= count) return -1;
            var self = rects[from];
            return direction == Left || direction == Right ? Sideways(rects, count, from, self, direction == Right)
                : Vertical(rects, count, from, self, direction == Up);
        }

        private static int Sideways(IReadOnlyList<Rect> rects, int count, int from, Rect self, bool right)
        {
            int best = -1;
            float bestGap = float.MaxValue, bestShared = 0;
            for (int i = 0; i < count; i++)
            {
                if (i == from) continue;
                var other = rects[i];
                float step = other.center.x - self.center.x;
                if ((right ? step : -step) < .5f || !SameRow(self, other)) continue;
                float gap = Mathf.Abs(step);
                float shared = Mathf.Min(self.yMax, other.yMax) - Mathf.Max(self.yMin, other.yMin);
                if (gap < bestGap - .5f || (gap < bestGap + .5f && shared > bestShared))
                {
                    best = i;
                    bestGap = gap;
                    bestShared = shared;
                }
            }
            return best;
        }

        private static int Vertical(IReadOnlyList<Rect> rects, int count, int from, Rect self, bool up)
        {
            // The nearest control of another row that way names the row to go to.
            int nearest = -1;
            float nearestGap = float.MaxValue, nearestSide = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (!Beyond(rects[i], self, i == from, up)) continue;
                float gap = Gap(rects[i], self, up), side = Mathf.Abs(rects[i].center.x - self.center.x);
                if (gap < nearestGap - .5f || (gap < nearestGap + .5f && side < nearestSide))
                {
                    nearest = i;
                    nearestGap = gap;
                    nearestSide = side;
                }
            }
            if (nearest < 0) return -1;
            // In that row: the control above or below the middle of this one, else the one that covers most of its
            // width, else the nearest.
            var row = rects[nearest];
            int best = nearest;
            float bestScore = Score(row, self);
            for (int i = 0; i < count; i++)
            {
                var other = rects[i];
                if (i == nearest || !Beyond(other, self, i == from, up)) continue;
                // Keep adjacent entries in a column together when a small key beside them straddles the gap.
                bool adjacent = Mathf.Abs(other.xMin - self.xMin) < .5f && Mathf.Abs(other.xMax - self.xMax) < .5f
                    && Gap(other, self, up) <= CasingKit.Gap;
                if (!adjacent && !SameRow(other, row)) continue;
                float score = Score(other, self);
                // A tall neighbour can span more than one equally aligned row. Take the nearest, in either array order.
                if (score > bestScore || (score == bestScore && Gap(other, self, up) < Gap(rects[best], self, up)))
                {
                    best = i;
                    bestScore = score;
                }
            }
            return best;
        }

        private static bool Beyond(Rect other, Rect self, bool same, bool up)
        {
            if (same || SameRow(self, other)) return false;
            return up ? other.center.y > self.center.y : other.center.y < self.center.y;
        }

        private static float Gap(Rect other, Rect self, bool up) => Mathf.Max(0, up ? other.yMin - self.yMax : self.yMin - other.yMax);

        /// <summary>Higher is better: under the middle beats any shared width, shared width beats distance.</summary>
        private static float Score(Rect other, Rect self)
        {
            float middle = self.center.x;
            if (middle >= other.xMin && middle <= other.xMax) return 1e6f - Mathf.Abs(other.center.x - middle);
            float shared = Mathf.Min(self.xMax, other.xMax) - Mathf.Max(self.xMin, other.xMin);
            return shared > 0 ? shared : -Mathf.Abs(other.center.x - middle);
        }
    }

    /// <summary>
    /// Gives the selected control of a window its four neighbours after <see cref="CasingNav"/>, every frame, from where
    /// the controls stand now (pages, lists and rows come and go). Controls with ways of their own (lists, pick rows) and
    /// controls without any are left alone. Sits on every window card; only one works per frame.
    /// </summary>
    public sealed class CasingNavigator : MonoBehaviour
    {
        private static Selectable[] all = new Selectable[128];
        private static readonly List<Selectable> Set = new List<Selectable>(128);
        private static readonly List<Rect> Rects = new List<Rect>(128);
        private static readonly Vector3[] Corners = new Vector3[4];
        private static readonly HashSet<int> Wired = new HashSet<int>();
        private static int doneFrame = -1;

        /// <summary>
        /// A window of its own screen keeps the focus: when the control that had it is gone (a row that left the list, a
        /// screen that set none), the first control of the window takes it, so keyboard and gamepad never stand nowhere.
        /// </summary>
        public bool KeepFocus;

        private Canvas root;

        private void LateUpdate()
        {
            if (doneFrame == Time.frameCount) return;
            var events = EventSystem.current;
            var chosen = events ? events.currentSelectedGameObject : null;
            if (!chosen || !chosen.activeInHierarchy)
            {
                // A screen that chooses its own first control does so while it opens, before this; one that chooses it
                // later simply takes the focus over.
                if (KeepFocus && events) Refocus(events);
                return;
            }
            if (!root)
            {
                var canvas = GetComponentInParent<Canvas>();
                if (!canvas) return;
                root = canvas.rootCanvas;
            }
            if (!chosen.transform.IsChildOf(root.transform)) return;
            doneFrame = Time.frameCount;
            var selected = chosen.GetComponent<Selectable>();
            if (selected) Wire(selected, (RectTransform)root.transform);
        }

        /// <summary>Gives the focus to the first control of the window in reading order, its body before its head.</summary>
        private bool Refocus(EventSystem events)
        {
            var card = GetComponent<CasingCard>();
            Transform body = card && card.Window != null ? card.Window.Body : null;
            if (all.Length < Selectable.allSelectableCount) all = new Selectable[Mathf.NextPowerOfTwo(Selectable.allSelectableCount)];
            int total = Selectable.AllSelectablesNoAlloc(all);
            Selectable best = null;
            bool bestInBody = false;
            Vector2 bestAt = default;
            for (int i = 0; i < total; i++)
            {
                var other = all[i];
                all[i] = null;
                if (!other || !other.transform.IsChildOf(transform) || other.navigation.mode == Navigation.Mode.None || !other.IsInteractable()) continue;
                bool inBody = body && other.transform.IsChildOf(body);
                var bounds = Bounds((RectTransform)other.transform, (RectTransform)transform);
                var at = new Vector2(bounds.xMin, bounds.yMax);
                bool better = !best || (inBody && !bestInBody) ||
                    (inBody == bestInBody && (at.y > bestAt.y + 8 || (at.y > bestAt.y - 8 && at.x < bestAt.x)));
                if (!better) continue;
                best = other;
                bestInBody = inBody;
                bestAt = at;
            }
            if (!best) return false;
            events.SetSelectedGameObject(best.gameObject);
            return true;
        }

        /// <summary>True when <paramref name="control"/> takes its neighbours from the rows of its window.</summary>
        public static bool Leads(Selectable control) =>
            control && (control.navigation.mode == Navigation.Mode.Automatic || Wired.Contains(control.GetInstanceID()));

        /// <summary>Sets the four neighbours of <paramref name="selected"/> among the usable controls of its canvas.</summary>
        public static void Wire(Selectable selected)
        {
            var canvas = selected ? selected.GetComponentInParent<Canvas>() : null;
            if (canvas) Wire(selected, (RectTransform)canvas.rootCanvas.transform);
        }

        /// <summary>Sets the four neighbours of <paramref name="selected"/> among the usable controls under <paramref name="space"/>.</summary>
        public static void Wire(Selectable selected, RectTransform space)
        {
            if (!Leads(selected)) return;
            if (all.Length < Selectable.allSelectableCount) all = new Selectable[Mathf.NextPowerOfTwo(Selectable.allSelectableCount)];
            int total = Selectable.AllSelectablesNoAlloc(all);
            Set.Clear();
            Rects.Clear();
            int from = -1;
            for (int i = 0; i < total; i++)
            {
                var other = all[i];
                all[i] = null;
                if (!other || !other.transform.IsChildOf(space)) continue;
                if (other != selected && (other.navigation.mode == Navigation.Mode.None || !other.IsInteractable())) continue;
                if (other == selected) from = Set.Count;
                Set.Add(other);
                Rects.Add(Bounds((RectTransform)other.transform, space));
            }
            if (from < 0)
            {
                Set.Clear();
                return;
            }
            // A slider moves its knob with left and right. A text field needs no exception: while it is edited it takes
            // every key itself and nothing moves the focus.
            bool sideways = !(selected is Slider slider && (slider.direction == Slider.Direction.LeftToRight || slider.direction == Slider.Direction.RightToLeft));
            var next = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = At(CasingNav.Next(Rects, Set.Count, from, CasingNav.Up)),
                selectOnDown = At(CasingNav.Next(Rects, Set.Count, from, CasingNav.Down)),
                selectOnLeft = sideways ? At(CasingNav.Next(Rects, Set.Count, from, CasingNav.Left)) : null,
                selectOnRight = sideways ? At(CasingNav.Next(Rects, Set.Count, from, CasingNav.Right)) : null
            };
            var now = selected.navigation;
            if (now.mode != next.mode || now.selectOnUp != next.selectOnUp || now.selectOnDown != next.selectOnDown ||
                now.selectOnLeft != next.selectOnLeft || now.selectOnRight != next.selectOnRight)
            {
                Wired.Add(selected.GetInstanceID());
                selected.navigation = next;
            }
            Set.Clear();
        }

        private static Selectable At(int index) => index < 0 ? null : Set[index];

        private static Rect Bounds(RectTransform rect, RectTransform space)
        {
            rect.GetWorldCorners(Corners);
            Vector2 a = space.InverseTransformPoint(Corners[0]), b = space.InverseTransformPoint(Corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
    }
}
