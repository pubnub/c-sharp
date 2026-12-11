using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>
/// The groups check. RealTreeGroupsAreConsistent checks groups.json against the test classes and, when the live
/// workflow exists, its group input. The other tests feed the check in-memory data, one failure each.
/// </summary>
[TestFixture]
public class GroupsTests
{
    private static readonly GroupDef Messaging = new("messaging", new[] { "open" },
        new[] { "NS.PublishDocsTests" });

    private static readonly GroupDef Datasync = new("datasync", new[] { "datasync" },
        new[] { "NS.DataSyncDocsTests" });

    [Test]
    public void RealTreeGroupsAreConsistent()
    {
        var root = Env.RepositoryRoot();
        Assert.That(root, Is.Not.Null, "the repository root holding src/Pubnub.sln was not found");

        var projectDir = SnippetScan.ProjectDir(root!);
        var groupsPath = Path.Combine(projectDir, Manifest.GroupsFile);
        Assert.That(File.Exists(groupsPath), Is.True, "groups.json is missing");
        var groups = GroupsCheck.ReadGroups(Equivalence.ReadLf(groupsPath));
        var classes = SnippetScan.Scan(root!).TestClasses;

        IReadOnlyList<string>? choices = null;
        var workflow = Path.Combine(root!, GroupsCheck.WorkflowPath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(workflow))
        {
            choices = GroupsCheck.ReadWorkflowChoices(Equivalence.ReadLf(workflow));
            Assert.That(choices, Is.Not.Null, "the workflow has no group input");
        }
        else
        {
            TestContext.Progress.WriteLine(
                $"note: {GroupsCheck.WorkflowPath} does not exist yet, the workflow choices are not checked");
        }

        var problems = GroupsCheck.Check(groups, classes, choices);
        Assert.That(problems, Is.Empty, string.Join("\n", problems));
    }

    [Test]
    public void ValidConfigurationPasses()
    {
        var classes = new[]
        {
            new TestClassInfo("NS.PublishDocsTests", "a.cs", new[] { "open" }),
            new TestClassInfo("NS.DataSyncDocsTests", "b.cs", new[] { "datasync" }),
        };
        var problems = GroupsCheck.Check(new[] { Messaging, Datasync }, classes,
            new[] { "messaging", "datasync", "all" });
        Assert.That(problems, Is.Empty, string.Join("\n", problems));
    }

    [Test]
    public void ClassInNoGroupFails()
    {
        var classes = new[] { new TestClassInfo("NS.Orphan", "a.cs", new[] { "open" }) };
        var problems = GroupsCheck.Check(new[] { Messaging }, classes, null);
        AssertContains(problems, "NS.Orphan is in no group");
    }

    [Test]
    public void ClassInTwoGroupsFails()
    {
        var groups = new[]
        {
            Messaging,
            new GroupDef("other", new[] { "open" }, new[] { "NS.PublishDocsTests" }),
        };
        var classes = new[] { new TestClassInfo("NS.PublishDocsTests", "a.cs", new[] { "open" }) };
        var problems = GroupsCheck.Check(groups, classes, null);
        AssertContains(problems, "NS.PublishDocsTests is in two groups");
    }

    [Test]
    public void ListedClassThatDoesNotExistFails()
    {
        var classes = new[] { new TestClassInfo("NS.PublishDocsTests", "a.cs", new[] { "open" }) };
        var problems = GroupsCheck.Check(new[] { Messaging, Datasync }, classes, null);
        AssertContains(problems, "groups.json lists NS.DataSyncDocsTests in group datasync");
    }

    [Test]
    public void UndeclaredRoleFails()
    {
        var classes = new[] { new TestClassInfo("NS.PublishDocsTests", "a.cs", new[] { "open", "pam" }) };
        var problems = GroupsCheck.Check(new[] { Messaging }, classes, null);
        AssertContains(problems, "uses the role pam, which group messaging does not list");
    }

    [Test]
    public void WorkflowChoicesMismatchFails()
    {
        var classes = new[] { new TestClassInfo("NS.PublishDocsTests", "a.cs", new[] { "open" }) };
        var problems = GroupsCheck.Check(new[] { Messaging }, classes, new[] { "messaging", "stale" });
        AssertContains(problems, "lacks the choices all");
        AssertContains(problems, "extra choices stale");
    }

    [Test]
    public void WorkflowChoicesAreReadFromTheGroupInput()
    {
        const string yaml = """
            on:
              workflow_dispatch:
                inputs:
                  group:
                    description: "Group"
                    required: false
                    type: choice
                    options:
                      - messaging
                      - datasync
                      - all
                  filter:
                    type: string
            """;
        var choices = GroupsCheck.ReadWorkflowChoices(yaml);
        Assert.That(choices, Is.EqualTo(new[] { "messaging", "datasync", "all" }));
    }

    [Test]
    public void WorkflowWithoutGroupInputReadsAsNull()
    {
        Assert.That(GroupsCheck.ReadWorkflowChoices("on:\n  push:\n"), Is.Null);
    }

    private static void AssertContains(IReadOnlyList<string> problems, string expected)
    {
        var found = problems.Any(problem => problem.Contains(expected, StringComparison.Ordinal));
        Assert.That(found, Is.True, $"expected a problem containing: {expected}; got: {string.Join(" | ", problems)}");
    }
}
