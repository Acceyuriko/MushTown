namespace MushTown.Shared;

// Samples one exported Spine 2.1 rig at an exact time. The animation keeps
// playing only in memory: no assets or other rigs are loaded here. Setup and
// timeline IK are solved; event crossings are returned in Events and sent to
// EventFired for the trigger layer.
public sealed class BossSpineAnimator
{
    public struct BonePose
    {
        public float M00, M01, M10, M11;
        public float X, Y, Rotation, ScaleX, ScaleY;
        public bool FlipX, FlipY;
    }

    private readonly SpineRigData _data;
    private readonly float[] _x;
    private readonly float[] _y;
    private readonly float[] _rotation;
    private readonly float[] _rotationIk;
    private readonly float[] _scaleX;
    private readonly float[] _scaleY;
    private readonly bool[] _flipX;
    private readonly bool[] _flipY;
    private readonly float[] _colors;
    private readonly float[]?[] _ffds;
    private readonly int[] _drawOrder;
    private readonly int[] _unchanged;
    private readonly bool[] _hidden;
    private readonly List<SpineRigEventFire> _events = new();
    private SpineRigAnimation? _animation;
    private float _time;
    private float _eventTime;

    public BonePose[] Bones { get; }
    public BonePose Bone(string name) => Bones[_data.Bones.FindIndex(b => b.Name == name)];
    public string?[] Attachments { get; }
    public float[] Colors => _colors;
    public float[]?[] Ffds => _ffds;
    public int[] DrawOrder => _drawOrder;
    public SpineRigData Data => _data;
    public string? AnimationName { get; private set; }
    public float Time => _time;
    public float Duration => _animation?.Duration ?? 0f;
    public bool Loop { get; private set; }
    public bool Ended { get; private set; }
    public bool IgnoreFlipTimelines { get; set; }
    public IReadOnlyList<SpineRigEventFire> Events => _events;
    public event Action<SpineRigEventFire>? EventFired;

    // The skin an attachment is taken from: the selected skin, else the default one (Spine's default fallback); null: neither has it.
    public static string? FindAttachmentSkin(SpineRigData data, string slot, string name)
    {
        if (data.Skins[data.DefaultSkin].TryGetValue(slot, out var selected)
            && selected.ContainsKey(name))
            return data.DefaultSkin;
        if (data.DefaultSkin != "default"
            && data.Skins.TryGetValue("default", out var defaultSkin)
            && defaultSkin.TryGetValue(slot, out var fallback)
            && fallback.ContainsKey(name))
            return "default";
        return null;
    }

    public static SpineRigAttachment? FindAttachment(SpineRigData data, string slot, string name)
    {
        string? skin = FindAttachmentSkin(data, slot, name);
        return skin == null ? null : data.Skins[skin][slot][name];
    }

    // The points of the rig's bounding box in this pose (attachment type 1: the Zakum body's box_body, an arm's R_Arm_00N_bound), x y pairs from the rig origin with y down like
    // the map's; null: the pose has no box.
    public float[]? BoundingBox()
    {
        for (int i = 0; i < _data.Slots.Count; i++)
        {
            if (Attachments[i] is not { } name || FindAttachment(_data, _data.Slots[i].Name, name) is not { Type: 1 } box) continue;
            var bone = Bones[_data.Slots[i].Bone];
            var points = new float[box.Vertices.Length];
            for (int v = 0; v < points.Length; v += 2)
                (points[v], points[v + 1]) = (box.Vertices[v] * bone.M00 + box.Vertices[v + 1] * bone.M01 + bone.X, -(box.Vertices[v] * bone.M10 + box.Vertices[v + 1] * bone.M11 + bone.Y));
            return points;
        }
        return null;
    }

    public BossSpineAnimator(SpineRigData data)
    {
        _data = data;
        _x = new float[data.Bones.Count];
        _y = new float[data.Bones.Count];
        _rotation = new float[data.Bones.Count];
        _rotationIk = new float[data.Bones.Count];
        _scaleX = new float[data.Bones.Count];
        _scaleY = new float[data.Bones.Count];
        _flipX = new bool[data.Bones.Count];
        _flipY = new bool[data.Bones.Count];
        Bones = new BonePose[data.Bones.Count];
        Attachments = new string?[data.Slots.Count];
        _colors = new float[data.Slots.Count * 4];
        _ffds = new float[]?[data.Slots.Count];
        _drawOrder = new int[data.Slots.Count];
        _unchanged = new int[data.Slots.Count];
        _hidden = new bool[data.Slots.Count];
        Apply();
    }

    public void Play(string actionOrAnimation, bool loop)
    {
        string? name = null;
        if (_data.Actions.TryGetValue(actionOrAnimation, out string? mapped))
            name = mapped;
        else if (_data.Animations.ContainsKey(actionOrAnimation))
            name = actionOrAnimation;
        if (name == null || !_data.Animations.TryGetValue(name, out var animation))
            throw new InvalidDataException($"spine rig has no action or animation '{actionOrAnimation}'");
        PlayAnimation(animation, name, loop);
    }

    public void PlayAnimation(string name, bool loop)
    {
        if (!_data.Animations.TryGetValue(name, out var animation))
            throw new InvalidDataException($"spine rig has no animation '{name}'");
        PlayAnimation(animation, name, loop);
    }

    private void PlayAnimation(SpineRigAnimation animation, string name, bool loop)
    {
        _animation = animation;
        AnimationName = name;
        Loop = loop;
        _time = 0f;
        _eventTime = -1f;
        _events.Clear();
        Ended = false;
        Apply();
    }

    // Slots hidden by name (the phase 3 body hides its baked arms). The set
    // stays across animation changes and seeks; resetting a pose never clears it.
    public void SetSlotVisible(string name, bool visible)
    {
        int slot = _data.Slots.FindIndex(s => s.Name == name);
        if (slot < 0) throw new InvalidDataException($"spine rig has no slot '{name}'");
        _hidden[slot] = !visible;
    }

    public bool IsSlotHidden(int slot) => _hidden[slot];

    // Event progress is absolute (it keeps counting across loops), while the
    // displayed pose time wraps at the animation duration.
    public void Update(float deltaSeconds) => Seek((_eventTime < 0f ? 0f : _eventTime) + deltaSeconds);

    public void Seek(float seconds)
    {
        if (_animation == null) return;
        float previous = _eventTime;
        float requested = Math.Max(0f, seconds);
        _time = Math.Max(0f, seconds);
        float duration = _animation.Duration;
        if (duration <= 0f)
        {
            _time = 0f;
            Ended = !Loop;
        }
        else if (Loop)
        {
            _time %= duration;
            Ended = false;
        }
        else if (_time >= duration)
        {
            _time = duration;
            Ended = true;
        }
        else
        {
            Ended = false;
        }
        _eventTime = requested;
        Apply();
        _events.Clear();
        if (previous < 0f || requested >= previous)
        {
            if (Loop && duration > 0f)
                CollectLoopEvents(previous, requested, duration);
            else
                CollectEvents(previous, Math.Min(requested, duration));
        }
    }

    private void CollectLoopEvents(float from, float requested, float duration)
    {
        int first = from <= 0f ? 0 : (int)MathF.Floor(from / duration);
        int last = (int)MathF.Floor(requested / duration);
        for (int cycle = first; cycle <= last; cycle++)
        {
            float start = cycle * duration;
            CollectEvents(from - start, Math.Min(requested, start + duration) - start);
        }
    }

    private void CollectEvents(float from, float to)
    {
        if (_animation?.Events == null || to < from) return;
        foreach (var frame in _animation.Events)
        {
            if (frame.T <= from || frame.T > to) continue;
            var source = _data.Events[frame.Event];
            var fire = new SpineRigEventFire
            {
                Name = source.Name,
                Time = frame.T,
                Int = frame.Int,
                Float = frame.Float,
                String = frame.String,
            };
            _events.Add(fire);
            EventFired?.Invoke(fire);
        }
    }

    private void Apply()
    {
        Reset();
        if (_animation != null) ApplyAnimation(_animation, _time);
        Array.Copy(_rotation, _rotationIk, _rotation.Length);
        ComputeWorld();
        if (_data.Ik.Count > 0) ApplyIk(_animation, _time);
    }

    private void Reset()
    {
        for (int i = 0; i < _data.Bones.Count; i++)
        {
            var bone = _data.Bones[i];
            _x[i] = bone.X;
            _y[i] = bone.Y;
            _rotation[i] = bone.Rotation;
            _rotationIk[i] = bone.Rotation;
            _scaleX[i] = bone.ScaleX;
            _scaleY[i] = bone.ScaleY;
            _flipX[i] = bone.FlipX;
            _flipY[i] = bone.FlipY;
        }
        for (int i = 0; i < _data.Slots.Count; i++)
        {
            var slot = _data.Slots[i];
            Attachments[i] = slot.Attachment;
            for (int c = 0; c < 4; c++) _colors[i * 4 + c] = slot.Color[c];
            _ffds[i] = null;
            _drawOrder[i] = i;
        }
    }

    private void ApplyAnimation(SpineRigAnimation animation, float time)
    {
        if (animation.Bones != null)
            foreach (var timeline in animation.Bones)
                ApplyBone(timeline, time);
        if (animation.Slots != null)
            foreach (var timeline in animation.Slots)
                ApplySlot(timeline, time);
        if (animation.Ffd != null)
            foreach (var timeline in animation.Ffd)
                ApplyFfd(timeline, time);
        if (animation.DrawOrder != null)
            ApplyDrawOrder(animation.DrawOrder, time);
    }

    private void ApplyBone(SpineRigBoneTimeline timeline, float time)
    {
        int bone = timeline.Bone;
        var setup = _data.Bones[bone];
        if (timeline.Rotate != null)
        {
            var keys = timeline.Rotate;
            int key = LastKey(keys, time, k => k.T);
            if (key >= 0)
            {
                if (key == keys.Count - 1)
                {
                    _rotation[bone] = setup.Rotation + keys[key].V;
                }
                else
                {
                    var a = keys[key];
                    var b = keys[key + 1];
                    float percent = CurvePercent(a.C, (time - a.T) / (b.T - a.T));
                    float delta = b.V - a.V;
                    while (delta > 180)
                        delta -= 360;
                    while (delta < -180)
                        delta += 360;
                    _rotation[bone] = setup.Rotation + a.V + delta * percent;
                }
            }
        }
        if (timeline.Translate != null)
        {
            var keys = timeline.Translate;
            int key = LastKey(keys, time, k => k.T);
            if (key >= 0)
            {
                if (key == keys.Count - 1)
                {
                    _x[bone] = setup.X + keys[key].X;
                    _y[bone] = setup.Y + keys[key].Y;
                }
                else
                {
                    var a = keys[key];
                    var b = keys[key + 1];
                    float percent = CurvePercent(a.C, (time - a.T) / (b.T - a.T));
                    _x[bone] = setup.X + a.X + (b.X - a.X) * percent;
                    _y[bone] = setup.Y + a.Y + (b.Y - a.Y) * percent;
                }
            }
        }
        if (timeline.Scale != null)
        {
            var keys = timeline.Scale;
            int key = LastKey(keys, time, k => k.T);
            if (key >= 0)
            {
                if (key == keys.Count - 1)
                {
                    _scaleX[bone] = setup.ScaleX * keys[key].X;
                    _scaleY[bone] = setup.ScaleY * keys[key].Y;
                }
                else
                {
                    var a = keys[key];
                    var b = keys[key + 1];
                    float percent = CurvePercent(a.C, (time - a.T) / (b.T - a.T));
                    _scaleX[bone] = setup.ScaleX * (a.X + (b.X - a.X) * percent);
                    _scaleY[bone] = setup.ScaleY * (a.Y + (b.Y - a.Y) * percent);
                }
            }
        }
        if (!IgnoreFlipTimelines && timeline.FlipX != null)
        {
            var keys = timeline.FlipX;
            int key = LastKey(keys, time, k => k.T);
            if (key >= 0) _flipX[bone] = keys[key].V;
        }
        if (!IgnoreFlipTimelines && timeline.FlipY != null)
        {
            var keys = timeline.FlipY;
            int key = LastKey(keys, time, k => k.T);
            if (key >= 0) _flipY[bone] = keys[key].V;
        }
    }

    private void ApplySlot(SpineRigSlotTimeline timeline, float time)
    {
        int slot = timeline.Slot;
        if (timeline.Attachment != null)
        {
            var keys = timeline.Attachment;
            int key = LastKey(keys, time, k => k.T);
            if (key >= 0) Attachments[slot] = keys[key].Name;
        }
        if (timeline.Color != null)
        {
            var keys = timeline.Color;
            int key = LastKey(keys, time, k => k.T);
            if (key < 0) return;
            if (key == keys.Count - 1)
            {
                var c = keys[key];
                SetColor(slot, c.R, c.G, c.B, c.A);
            }
            else
            {
                var a = keys[key];
                var b = keys[key + 1];
                float percent = CurvePercent(a.C, (time - a.T) / (b.T - a.T));
                SetColor(slot,
                    a.R + (b.R - a.R) * percent,
                    a.G + (b.G - a.G) * percent,
                    a.B + (b.B - a.B) * percent,
                    a.A + (b.A - a.A) * percent);
            }
        }
    }

    private void SetColor(int slot, float r, float g, float b, float a)
    {
        _colors[slot * 4] = r;
        _colors[slot * 4 + 1] = g;
        _colors[slot * 4 + 2] = b;
        _colors[slot * 4 + 3] = a;
    }

    private void ApplyFfd(SpineRigFfdTimeline timeline, float time)
    {
        if (Attachments[timeline.Slot] != timeline.Attachment) return;
        if (timeline.Skin != FindAttachmentSkin(_data, _data.Slots[timeline.Slot].Name, timeline.Attachment)) return;
        var keys = timeline.Frames;
        int key = LastKey(keys, time, k => k.T);
        if (key < 0) return;
        if (key == keys.Count - 1)
        {
            _ffds[timeline.Slot] = keys[key].V;
            return;
        }
        var a = keys[key];
        var b = keys[key + 1];
        float percent = CurvePercent(a.C, (time - a.T) / (b.T - a.T));
        var ffd = new float[a.V.Length];
        for (int i = 0; i < ffd.Length; i++) ffd[i] = a.V[i] + (b.V[i] - a.V[i]) * percent;
        _ffds[timeline.Slot] = ffd;
    }

    private void ApplyDrawOrder(List<SpineRigDrawOrder> keys, float time)
    {
        int key = LastKey(keys, time, k => k.T);
        if (key < 0) return;
        var offsets = keys[key].Offsets;
        if (offsets.Count == 0) return;
        int count = _drawOrder.Length;
        Array.Fill(_drawOrder, -1);
        int original = 0, unchanged = 0;
        foreach (var offset in offsets)
        {
            while (original != offset.Slot) _unchanged[unchanged++] = original++;
            _drawOrder[original + offset.Offset] = original;
            original++;
        }
        while (original < count) _unchanged[unchanged++] = original++;
        for (int i = count - 1; i >= 0; i--)
            if (_drawOrder[i] == -1) _drawOrder[i] = _unchanged[--unchanged];
    }

    private void ComputeWorld()
    {
        for (int i = 0; i < _data.Bones.Count; i++)
        {
            var bone = _data.Bones[i];
            var pose = new BonePose();
            if (bone.Parent >= 0)
            {
                var parent = Bones[bone.Parent];
                pose.X = _x[i] * parent.M00 + _y[i] * parent.M01 + parent.X;
                pose.Y = _x[i] * parent.M10 + _y[i] * parent.M11 + parent.Y;
                pose.ScaleX = bone.InheritScale ? parent.ScaleX * _scaleX[i] : _scaleX[i];
                pose.ScaleY = bone.InheritScale ? parent.ScaleY * _scaleY[i] : _scaleY[i];
                pose.Rotation = bone.InheritRotation ? parent.Rotation + _rotationIk[i] : _rotationIk[i];
                pose.FlipX = parent.FlipX != _flipX[i];
                pose.FlipY = parent.FlipY != _flipY[i];
            }
            else
            {
                pose.X = _x[i];
                pose.Y = _y[i];
                pose.ScaleX = _scaleX[i];
                pose.ScaleY = _scaleY[i];
                pose.Rotation = _rotationIk[i];
                pose.FlipX = _flipX[i];
                pose.FlipY = _flipY[i];
            }
            float radians = pose.Rotation * MathF.PI / 180f;
            float cos = MathF.Cos(radians), sin = MathF.Sin(radians);
            pose.M00 = (pose.FlipX ? -cos : cos) * pose.ScaleX;
            pose.M01 = (pose.FlipX ? sin : -sin) * pose.ScaleY;
            pose.M10 = (pose.FlipY ? -sin : sin) * pose.ScaleX;
            pose.M11 = (pose.FlipY ? -cos : cos) * pose.ScaleY;
            Bones[i] = pose;
        }
    }

    // Spine 2.1 IkConstraint: the target bone is already posed by its own
    // timeline. Solve one- and two-bone chains, then refresh the world pose
    // before the next constraint.
    private void ApplyIk(SpineRigAnimation? animation, float time)
    {
        for (int i = 0; i < _data.Ik.Count; i++)
        {
            var constraint = _data.Ik[i];
            float mix = constraint.Mix;
            int bend = constraint.BendDirection;
            if (animation?.Ik != null)
            {
                var timeline = animation.Ik.FirstOrDefault(t => t.Ik == i);
                if (timeline != null && timeline.Frames.Count > 0)
                    SampleIk(timeline.Frames, time, ref mix, ref bend);
            }
            if (constraint.Bones.Length == 1)
                ApplyIk1(constraint.Bones[0], constraint.Target, mix);
            else if (constraint.Bones.Length == 2)
                ApplyIk2(constraint.Bones[0], constraint.Bones[1], constraint.Target, bend, mix);
            ComputeWorld();
        }
    }

    private void ApplyIk1(int boneIndex, int targetIndex, float alpha)
    {
        var bone = Bones[boneIndex];
        int parentIndex = _data.Bones[boneIndex].Parent;
        float parentRotation = parentIndex >= 0 && _data.Bones[boneIndex].InheritRotation
            ? Bones[parentIndex].Rotation
            : 0f;
        var target = Bones[targetIndex];
        float rotationIK = MathF.Atan2(target.Y - bone.Y, target.X - bone.X) * (180f / MathF.PI);
        if (bone.FlipX != bone.FlipY) rotationIK = -rotationIK;
        rotationIK -= parentRotation;
        _rotationIk[boneIndex] = _rotation[boneIndex] + (rotationIK - _rotation[boneIndex]) * alpha;
    }

    private void ApplyIk2(int parentIndex, int childIndex, int targetIndex, int bend, float alpha)
    {
        if (alpha == 0f)
        {
            _rotationIk[parentIndex] = _rotation[parentIndex];
            _rotationIk[childIndex] = _rotation[childIndex];
            return;
        }
        var parentData = _data.Bones[parentIndex];
        var childData = _data.Bones[childIndex];
        var parent = Bones[parentIndex];
        var child = Bones[childIndex];
        var target = Bones[targetIndex];
        float parentRotation = _rotation[parentIndex];
        float childRotation = _rotation[childIndex];
        float targetX = target.X, targetY = target.Y;
        if (parentData.Parent >= 0)
        {
            var parentParent = Bones[parentData.Parent];
            var local = WorldToLocal(parentParent, targetX, targetY);
            targetX = (local.X - _x[parentIndex]) * WorldScaleX(parentParent);
            targetY = (local.Y - _y[parentIndex]) * WorldScaleY(parentParent);
        }
        else
        {
            targetX -= _x[parentIndex];
            targetY -= _y[parentIndex];
        }
        float positionX, positionY;
        if (childData.Parent == parentIndex)
        {
            positionX = _x[childIndex];
            positionY = _y[childIndex];
        }
        else
        {
            var parentOfChild = Bones[childData.Parent];
            var world = LocalToWorld(parentOfChild, _x[childIndex], _y[childIndex]);
            var local = WorldToLocal(parent, world.X, world.Y);
            positionX = local.X;
            positionY = local.Y;
        }
        float childX = positionX * WorldScaleX(parent);
        float childY = positionY * WorldScaleY(parent);
        float offset = MathF.Atan2(childY, childX);
        float len1 = MathF.Sqrt(childX * childX + childY * childY);
        float len2 = childData.Length * WorldScaleX(child);
        float cosDenom = 2f * len1 * len2;
        if (cosDenom < 0.0001f)
        {
            _rotationIk[childIndex] = childRotation +
                (MathF.Atan2(targetY, targetX) * (180f / MathF.PI) - parentRotation - childRotation) * alpha;
            return;
        }
        float cos = (targetX * targetX + targetY * targetY - len1 * len1 - len2 * len2) / cosDenom;
        cos = Math.Clamp(cos, -1f, 1f);
        float childAngle = MathF.Acos(cos) * bend;
        float adjacent = len1 + len2 * cos;
        float opposite = len2 * MathF.Sin(childAngle);
        float parentAngle = MathF.Atan2(targetY * adjacent - targetX * opposite,
            targetX * adjacent + targetY * opposite);
        float rotation = (parentAngle - offset) * (180f / MathF.PI) - parentRotation;
        rotation = NormalizeAngle(rotation);
        _rotationIk[parentIndex] = parentRotation + rotation * alpha;
        rotation = (childAngle + offset) * (180f / MathF.PI) - childRotation;
        rotation = NormalizeAngle(rotation);
        _rotationIk[childIndex] = childRotation +
            (rotation + parent.Rotation - Bones[childData.Parent].Rotation) * alpha;
    }

    private void SampleIk(List<SpineRigIkKey> keys, float time, ref float mix, ref int bend)
    {
        if (time < keys[0].T) return;
        if (time >= keys[^1].T)
        {
            mix = keys[^1].Mix;
            bend = keys[^1].Bend;
            return;
        }
        int key = LastKey(keys, time, k => k.T);
        if (key < 0) return;
        var a = keys[key];
        var b = keys[key + 1];
        float percent = CurvePercent(a.C, (time - a.T) / (b.T - a.T));
        mix = a.Mix + (b.Mix - a.Mix) * percent;
        bend = a.Bend;
    }

    private static float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }

    private static (float X, float Y) WorldToLocal(BonePose bone, float x, float y)
    {
        float det = bone.M00 * bone.M11 - bone.M01 * bone.M10;
        float dx = x - bone.X, dy = y - bone.Y;
        return ((dx * bone.M11 - dy * bone.M01) / det, (dy * bone.M00 - dx * bone.M10) / det);
    }

    private static (float X, float Y) LocalToWorld(BonePose bone, float x, float y) =>
        (x * bone.M00 + y * bone.M01 + bone.X, x * bone.M10 + y * bone.M11 + bone.Y);

    private static float WorldScaleX(BonePose bone) => MathF.Sqrt(bone.M00 * bone.M00 + bone.M10 * bone.M10);

    private static float WorldScaleY(BonePose bone) => MathF.Sqrt(bone.M01 * bone.M01 + bone.M11 * bone.M11);

    private static int LastKey<T>(List<T> keys, float time, Func<T, float> timeOf)
    {
        int low = 0, high = keys.Count - 1, found = -1;
        while (low <= high)
        {
            int mid = (low + high) / 2;
            if (timeOf(keys[mid]) <= time)
            {
                found = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }
        return found;
    }

    private static float CurvePercent(float[]? curve, float percent)
    {
        if (curve == null) return percent;
        if (curve.Length == 0) return 0f;
        if (percent <= 0f) return 0f;
        if (percent >= 1f) return 1f;
        float low = 0f, high = 1f;
        for (int i = 0; i < 20; i++)
        {
            float t = (low + high) * 0.5f;
            if (Bezier(curve[0], curve[2], t) < percent) low = t;
            else high = t;
        }
        return Bezier(curve[1], curve[3], (low + high) * 0.5f);
    }

    private static float Bezier(float p1, float p2, float t)
    {
        float u = 1f - t;
        return 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t;
    }

}
