using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>
/// Offline checks of the support helpers: waits, retries, names and assertions. No network and no keys.
/// The fake results are built with the internal setters of the SDK types, through reflection, because the SDK does not
/// expose InternalsVisibleTo to this project.
/// </summary>
[TestFixture]
public class SupportTests
{
    [Test]
    public async Task EventuallyReturnsOnTheThirdTry()
    {
        var tries = 0;
        var value = await Wait.Eventually(
                () =>
                {
                    tries++;
                    return Task.FromResult(tries);
                },
                count => count == 3,
                "third try",
                interval: TimeSpan.FromMilliseconds(1))
            .ConfigureAwait(false);

        Assert.That(value, Is.EqualTo(3));
        Assert.That(tries, Is.EqualTo(3));
    }

    [Test]
    public void EventuallyTimesOutWithLabelDescriptionAndInnerException()
    {
        var failure = new InvalidOperationException("probe broke");
        var thrown = Assert.ThrowsAsync<TimeoutException>(() => Wait.Eventually<int>(
            () => Task.FromException<int>(failure),
            _ => true,
            "label-x",
            timeout: TimeSpan.FromMilliseconds(200),
            interval: TimeSpan.FromMilliseconds(20),
            describe: () => "described-text"));

        Assert.That(thrown, Is.Not.Null);
        Assert.That(thrown!.Message, Does.Contain("eventually (label-x) timed out after 0.2 s"));
        Assert.That(thrown.Message, Does.Contain("described-text"));
        Assert.That(thrown.Message, Does.Contain("probe broke"));
        Assert.That(thrown.InnerException, Is.SameAs(failure));
    }

    [Test]
    public async Task SettledNeedsConsecutivePassesAndResetsOnARejection()
    {
        var sequence = new Queue<bool>(new[] { true, true, false, true, true, true });
        var probes = 0;
        var settled = await Wait.Settled(
                () =>
                {
                    probes++;
                    return Task.FromResult(sequence.Dequeue());
                },
                passed => passed,
                "settled sequence",
                consecutive: 3,
                interval: TimeSpan.FromMilliseconds(1))
            .ConfigureAwait(false);

        Assert.That(settled, Is.True);
        Assert.That(probes, Is.EqualTo(6));
    }

    [Test]
    public void SettledTimeoutSaysHowManyPassesWereReached()
    {
        var thrown = Assert.ThrowsAsync<TimeoutException>(() => Wait.Settled(
            () => Task.FromResult(false),
            passed => passed,
            "never settles",
            consecutive: 2,
            interval: TimeSpan.FromMilliseconds(10),
            timeout: TimeSpan.FromMilliseconds(100)));

        Assert.That(thrown, Is.Not.Null);
        Assert.That(thrown!.Message, Does.Contain("settled (never settles) timed out after 0.1 s"));
        Assert.That(thrown.Message, Does.Contain("reached 0 of 2 consecutive passes"));
    }

    [TestCase(500, PNStatusCategory.PNUnknownCategory, true)]
    [TestCase(503, PNStatusCategory.PNUnknownCategory, true)]
    [TestCase(429, PNStatusCategory.PNUnknownCategory, true)]
    [TestCase(400, PNStatusCategory.PNBadRequestCategory, false)]
    [TestCase(403, PNStatusCategory.PNAccessDeniedCategory, false)]
    [TestCase(404, PNStatusCategory.PNUnknownCategory, false)]
    [TestCase(409, PNStatusCategory.PNUnknownCategory, false)]
    [TestCase(0, PNStatusCategory.PNNetworkIssuesCategory, true)]
    [TestCase(0, PNStatusCategory.PNTimeoutCategory, true)]
    [TestCase(0, PNStatusCategory.PNUnknownCategory, true)]
    public void IsTransientClassifiesStatuses(int code, PNStatusCategory category, bool expected)
    {
        Assert.That(Retry.IsTransient(ErrorStatus(code, category)), Is.EqualTo(expected));
    }

    [Test]
    public void IsTransientIsFalseForASuccess()
    {
        Assert.That(Retry.IsTransient(new PNStatus()), Is.False);
        Assert.That(Retry.IsTransient((PNStatus?)null), Is.False);
    }

    [Test]
    public void IsTransientClassifiesExceptions()
    {
        Assert.That(Retry.IsTransient(new HttpRequestException("reset")), Is.True);
        Assert.That(Retry.IsTransient(new TimeoutException("slow")), Is.True);
        Assert.That(Retry.IsTransient(new InvalidOperationException("bug")), Is.False);
        Assert.That(Retry.IsTransient(new InvalidOperationException("outer", new IOException("inner"))), Is.True);
    }

    [Test]
    public async Task TransientRetriesTwiceThenReturnsTheSuccess()
    {
        var calls = 0;
        var result = await Retry.Transient(
                () =>
                {
                    calls++;
                    return Task.FromResult(calls < 3
                        ? FakeResult("failed", ErrorStatus(503, PNStatusCategory.PNUnknownCategory))
                        : FakeResult("ok", new PNStatus()));
                },
                "fake call",
                attempts: 3,
                backoff: TimeSpan.FromMilliseconds(1))
            .ConfigureAwait(false);

        Assert.That(calls, Is.EqualTo(3));
        Assert.That(result.Status.Error, Is.False);
        Assert.That(result.Result, Is.EqualTo("ok"));
    }

    [Test]
    public async Task TransientActionRetriesTransientExceptionsOnly()
    {
        var calls = 0;
        await Retry.Transient(
                () =>
                {
                    calls++;
                    if (calls < 3)
                    {
                        throw new HttpRequestException("reset");
                    }

                    return Task.CompletedTask;
                },
                "fake action",
                backoff: TimeSpan.FromMilliseconds(1))
            .ConfigureAwait(false);
        Assert.That(calls, Is.EqualTo(3));

        Assert.ThrowsAsync<InvalidOperationException>(() => Retry.Transient(
            () => Task.FromException(new InvalidOperationException("bug")),
            "not transient",
            backoff: TimeSpan.FromMilliseconds(1)));
    }

    [Test]
    public async Task CreateWithRunUniqueIdReadsBackAfterA409OnARetry()
    {
        var creates = 0;
        var readBacks = 0;
        var result = await Retry.CreateWithRunUniqueId(
                () =>
                {
                    creates++;
                    return Task.FromResult(creates == 1
                        ? FakeResult("", ErrorStatus(503, PNStatusCategory.PNUnknownCategory))
                        : FakeResult("", ErrorStatus(409, PNStatusCategory.PNUnknownCategory)));
                },
                () =>
                {
                    readBacks++;
                    return Task.FromResult(FakeResult("stored", new PNStatus()));
                },
                "create")
            .ConfigureAwait(false);

        Assert.That(creates, Is.EqualTo(2));
        Assert.That(readBacks, Is.EqualTo(1));
        Assert.That(result.Result, Is.EqualTo("stored"));
    }

    [Test]
    public async Task CreateWithRunUniqueIdReturnsAFirstAttempt409AsItIs()
    {
        var readBacks = 0;
        var result = await Retry.CreateWithRunUniqueId(
                () => Task.FromResult(FakeResult("", ErrorStatus(409, PNStatusCategory.PNUnknownCategory))),
                () =>
                {
                    readBacks++;
                    return Task.FromResult(FakeResult("stored", new PNStatus()));
                },
                "create")
            .ConfigureAwait(false);

        Assert.That(result.Status.StatusCode, Is.EqualTo(409));
        Assert.That(result.Status.Error, Is.True);
        Assert.That(readBacks, Is.EqualTo(0));
    }

    [Test]
    public void UniqueSuffixIsFourteenBase36CharactersAndNeverRepeats()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var wrongLength = 0;
        var wrongCharacter = 0;
        for (var i = 0; i < 10000; i++)
        {
            var suffix = Unique.Suffix();
            if (suffix.Length != 14)
            {
                wrongLength++;
            }

            if (!suffix.All(ch => (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'z')))
            {
                wrongCharacter++;
            }

            seen.Add(suffix);
        }

        Assert.That(wrongLength, Is.EqualTo(0), "a suffix was not 14 characters");
        Assert.That(wrongCharacter, Is.EqualTo(0), "a suffix had a character outside [0-9a-z]");
        Assert.That(seen.Count, Is.EqualTo(10000), "suffixes were repeated");
    }

    [Test]
    public void UniqueNameJoinsThePrefixAndASuffix()
    {
        var name = Unique.Name("docs-snippets-channel");
        Assert.That(name.StartsWith("docs-snippets-channel-", StringComparison.Ordinal), Is.True);
        Assert.That(name.Length, Is.EqualTo("docs-snippets-channel-".Length + 14));
    }

    [Test]
    public void TimetokenAcceptsASeventeenDigitValue()
    {
        Assertions.Timetoken(16123456789012345L, "fixed timetoken");
    }

    [Test]
    public void TimetokenRejectsAValueThatIsNotSeventeenDigits()
    {
        Assert.Throws<AssertionException>(() => Assertions.Timetoken(1234567890123456L, "sixteen digits"));
    }

    [Test]
    public void NoErrorAcceptsASuccessAndRejectsAnErrorOrANull()
    {
        Assertions.NoError(new PNStatus(), "publish");
        Assert.Throws<AssertionException>(() =>
            Assertions.NoError(ErrorStatus(400, PNStatusCategory.PNBadRequestCategory), "publish"));
        Assert.Throws<AssertionException>(() => Assertions.NoError(null, "publish"));
    }

    private static PNStatus ErrorStatus(int code, PNStatusCategory category)
    {
        return new PNStatus(
            new InvalidOperationException("fake error"),
            PNOperationType.PNPublishOperation,
            category,
            null,
            null,
            code);
    }

    private static PNResult<T> FakeResult<T>(T value, PNStatus status)
    {
        var result = new PNResult<T>();
        SetInternal(result, "Result", value);
        SetInternal(result, "Status", status);
        return result;
    }

    private static void SetInternal(object target, string property, object? value)
    {
        var setter = target.GetType().GetProperty(property)!.GetSetMethod(nonPublic: true)!;
        setter.Invoke(target, new[] { value });
    }
}
