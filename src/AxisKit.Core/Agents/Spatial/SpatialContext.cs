using System.Collections.Immutable;
using AxisKit.Core.Scene;

namespace AxisKit.Core.Agents.Spatial;

/// <summary>Annotation IDs remain stable while their targets move. Missing targets are never rebound by label.</summary>
public sealed record SceneNote(Guid Id, SceneTarget Target, string Text, bool Resolved = false);
public sealed record EntityField(string Name, string Value);
public sealed record EntityLink(string Relation, SceneTarget Target);

/// <summary>A local selection, property and note store for one scene identity domain. Use on the owning thread.</summary>
public sealed class SpatialContext
{
    private readonly Dictionary<SceneTarget, (ImmutableArray<EntityField> Fields, ImmutableArray<EntityLink> Links)> _metadata = [];
    private readonly Dictionary<SceneTarget, AgentEntity> _references = [];
    public SceneFrame Frame { get; private set; }
    public SceneTarget? Selection { get; private set; }
    public SceneAnchor? Anchor => Selection == null ? null : Frame.Resolve(Selection);
    public ImmutableList<SceneNote> Notes { get; private set; } = [];
    public ImmutableArray<AgentEntity> Entities { get; private set; }
    public event EventHandler? Changed;
    public event EventHandler<AgentEntity>? ReferenceRequested;

    public SpatialContext(SceneFrame frame)
    {
        Frame = frame ?? throw new ArgumentNullException(nameof(frame));
        Index();
    }

    public static string Key(SceneTarget target) => $"{target.Kind}/{target.Id}";

    private void Index()
    {
        _references.Clear();
        var vehicleLabels = Frame.Vehicles.Where(v => v.Position.IsFinite && double.IsFinite(v.Heading))
            .ToLookup(v => v.Target, v => v.Label);
        var markerLabels = Frame.Markers.Where(m => m.Position.IsFinite).ToLookup(m => m.Target, m => m.Label);
        foreach (var target in Frame.GetTargets())
        {
            var label = vehicleLabels[target].FirstOrDefault() ?? markerLabels[target].FirstOrDefault();
            _references.Add(target, new(Key(target), string.IsNullOrWhiteSpace(label) ? target.Id : label));
        }
        Entities = [.. _references.Values];
    }

    public void Update(SceneFrame frame)
    {
        Frame = frame ?? throw new ArgumentNullException(nameof(frame));
        Index();
        if (Selection != null && !_references.ContainsKey(Selection)) Selection = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Select(SceneTarget? target)
    {
        if (target != null && !_references.ContainsKey(target)) return false;
        if (Selection != target)
        {
            Selection = target;
            Changed?.Invoke(this, EventArgs.Empty);
        }
        return true;
    }

    public bool Reference(SceneTarget target)
    {
        if (!_references.TryGetValue(target, out var entity)) return false;
        ReferenceRequested?.Invoke(this, entity);
        return true;
    }

    public void SetDetails(SceneTarget target, IEnumerable<EntityField> fields, IEnumerable<EntityLink> links)
    {
        if (!_references.ContainsKey(target)) throw new ArgumentException("Unknown target.", nameof(target));
        _metadata[target] = ([.. fields], [.. links]);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public ImmutableArray<EntityField> Fields =>
        Selection != null && _metadata.TryGetValue(Selection, out var data) ? data.Fields : [];
    public ImmutableArray<EntityLink> Links =>
        Selection != null && _metadata.TryGetValue(Selection, out var data) ? data.Links : [];

    public SceneNote Annotate(SceneTarget target, string text)
    {
        if (!_references.ContainsKey(target)) throw new ArgumentException("Unknown target.", nameof(target));
        var note = new SceneNote(Guid.NewGuid(), target, Validate(text));
        Notes = Notes.Add(note);
        Changed?.Invoke(this, EventArgs.Empty);
        return note;
    }

    public bool Edit(Guid id, string text) => Change(id, note => note with { Text = Validate(text) });
    public bool Resolve(Guid id, bool resolved) => Change(id, note => note with { Resolved = resolved });
    public bool Remove(Guid id) => Change(id, _ => null);

    private bool Change(Guid id, Func<SceneNote, SceneNote?> update)
    {
        var index = Notes.FindIndex(n => n.Id == id);
        if (index < 0) return false;
        var next = update(Notes[index]);
        Notes = next == null ? Notes.RemoveAt(index) : Notes.SetItem(index, next);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private static string Validate(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        return text.Length > 512 ? throw new ArgumentOutOfRangeException(nameof(text)) : text.Trim();
    }
}
