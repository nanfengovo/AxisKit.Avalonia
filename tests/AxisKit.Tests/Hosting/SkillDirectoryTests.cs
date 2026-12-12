using AxisKit.Hosting.Skills;

namespace AxisKit.Tests.Hosting;

public sealed class SkillDirectoryTests
{
    [Fact]
    public void LoadsOnlyDirectManifestsWithoutEnablingThem()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(root.CreateSubdirectory("sample").FullName, "SKILL.md");
            root.CreateSubdirectory("ignored");
            const string markdown = "---\nname: sample\ndescription: test\n---\nExample";
            File.WriteAllText(path, markdown);
            var registry = SkillDirectory.Load(root.FullName);
            Assert.False(Assert.Single(registry.Entries).Installed);
            registry.Install("sample");
            registry.SetEnabled("sample", true);
            Assert.Equal("Example", Assert.Single(registry.Entries).Manifest.Instructions);
            File.WriteAllText(path, markdown.Replace("sample", "other"));
            Assert.Throws<InvalidDataException>(() => SkillDirectory.Load(root.FullName));
            File.WriteAllText(path, new string('a', 262145));
            Assert.Throws<InvalidDataException>(() => SkillDirectory.Load(root.FullName));
        }
        finally { root.Delete(true); }
    }
}
