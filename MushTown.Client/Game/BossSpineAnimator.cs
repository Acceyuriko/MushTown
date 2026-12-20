using MushTown.Shared;

namespace MushTown.Client;

// Samples one exported Spine 2.1 rig at an exact time. The animation keeps
// playing only in memory: no assets or other rigs are loaded here. Events and
// IK are left out for now; 8800102 has no IK timelines and events stay data.
internal sealed class BossSpineAnimator
{
    internal struct BonePose
    {
        public float M00, M01, M10, M11;
        public float X, Y, Rotation, ScaleX, ScaleY;
        public bool FlipX, FlipY;
    }

    private readonly SpineRigData _data;
    private readonly float[] _x;
    private readonly float[] _y;
    private readonly float[] _rotation;
    private readonly float[] _scaleX;
    private readonly float[] _scaleY;
    private readonly bool[] _flipX;
    private readonly bool[] _flipY;
    private readonly float[] _colors;
    private readonly float[]?[] _ffds;
    private readonly int[] _drawOrder;
    private readonly int[] _unchanged;
    private readonly bool[] _hidden;
    private SpineRigAnimation? _animation;
    private float _time;

    internal BonePose[] Bones { get; }
    internal string?[] Attachments { get; }
    internal float[] Colors => _colors;
    internal float[]?[] Ffds => _ffds;
    internal int[] DrawOrder => _drawOrder;
    internal string? AnimationName { get; private set; }
    internal float Time => _time;
    internal float Duration => _animation?.Duration ?? 0f;
    internal bool Loop { get; private set; }
    internal bool Ended { get; private set; }
    internal bool IgnoreFlipTimelines { get; set; }

    internal BossSpineAnimator(SpineRigData data)
    {
        _data = data;
        _x = new float[data.Bones.Count];
        _y = new float[data.Bones.Count];
        _rotation = new float[data.Bones.Count];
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

    internal void Play(string actionOrAnimation, bool loop)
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

    internal void PlayAnimation(string name, bool loop)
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
        Ended = false;
        Apply();
    }

    // Slots hidden by name (the phase 3 body hides its baked arms). The set
    // stays across animation changes and seeks; resetting a pose never clears it.
    internal void SetSlotVisible(string name, bool visible)
    {
        int slot = _data.Slots.FindIndex(s => s.Name == name);
        if (slot < 0) throw new InvalidDataException($"spine rig has no slot '{name}'");
        _hidden[slot] = !visible;
    }

    internal bool IsSlotHidden(int slot) => _hidden[slot];

    internal void Update(float deltaSeconds) => Seek(_time + deltaSeconds);

    internal void Seek(float seconds)
    {
        if (_animation == null) return;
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
        Apply();
    }

    private void Apply()
    {
        Reset();
        if (_animation != null) ApplyAnimation(_animation, _time);
        ComputeWorld();
    }

    private void Reset()
    {
        for (int i = 0; i < _data.Bones.Count; i++)
        {
            var bone = _data.Bones[i];
            _x[i] = bone.X;
            _y[i] = bone.Y;
            _rotation[i] = bone.Rotation;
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
                pose.Rotation = bone.InheritRotation ? parent.Rotation + _rotation[i] : _rotation[i];
                pose.FlipX = parent.FlipX != _flipX[i];
                pose.FlipY = parent.FlipY != _flipY[i];
            }
            else
            {
                pose.X = _x[i];
                pose.Y = _y[i];
                pose.ScaleX = _scaleX[i];
                pose.ScaleY = _scaleY[i];
                pose.Rotation = _rotation[i];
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
