// <copyright file="CodeRecordingLocatorTests.cs" company="WebDriverBiDi.NET Committers">
// Copyright (c) WebDriverBiDi.NET Committers. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Dramaturge;

using System.Text.Json.Nodes;
using Dramaturge.TestUtilities;
using WebDriverBiDi;
using WebDriverBiDi.BrowsingContext;
using static Dramaturge.TestUtilities.RecorderMessages;

// The element acted on is node-1; the fake finds it alone with one kind of locator, and among others with the rest.
public class CodeRecordingLocatorTests
{
    private const string Target = "node-1";

    [Theory]
    [InlineData("testId", true, "page.GetByTestId(\"save\")")]
    [InlineData("role+name", true, "page.GetByRole(\"button\", \"Save\")")]
    [InlineData("label", false, "page.GetByLabel(\"Email\")")]
    [InlineData("label", true, "page.GetByLabel(\"Email\", exact: true)")]
    [InlineData("placeholder", false, "page.GetByPlaceholder(\"you@example.com\")")]
    [InlineData("placeholder", true, "page.GetByPlaceholder(\"you@example.com\", exact: true)")]
    [InlineData("alt", false, "page.GetByAltText(\"Logo\")")]
    [InlineData("alt", true, "page.GetByAltText(\"Logo\", exact: true)")]
    [InlineData("title", false, "page.GetByTitle(\"Tip\")")]
    [InlineData("title", true, "page.GetByTitle(\"Tip\", exact: true)")]
    [InlineData("text", false, "page.GetByText(\"Save now\")")]
    [InlineData("text", true, "page.GetByText(\"Save now\", exact: true)")]
    [InlineData("role", true, "page.GetByRole(\"button\")")]
    public async Task FirstCandidateFindingTheElementAloneIsChosen(string kind, bool exact, string expected)
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind == kind && request.Exact == exact ? [Target] : [Target, "node-9"]);

        string statement = await RecordClickAsync(driver, session, page, Facts());

        Assert.Equal($"await {expected}.ClickAsync();", statement);
    }

    [Fact]
    public async Task ElementFoundOnlyAmongOthersIsTheFirstCandidatesMatchAtItsIndex()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind == "testId" ? ["node-9", Target] : request.Kind == "role" ? ["node-8", "node-9", Target] : []);

        string statement = await RecordClickAsync(driver, session, page, Facts());

        Assert.Equal("await page.GetByTestId(\"save\").Nth(1).ClickAsync();", statement);
    }

    [Fact]
    public async Task ElementIsFoundWithinTheNearestAncestorFoundAlone()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        JsonObject form = new() { ["role"] = "form", ["name"] = "Sign in", ["cssPath"] = "#login", ["labels"] = new JsonArray() };
        JsonObject panel = new() { ["testId"] = "panel", ["role"] = "generic", ["cssPath"] = "#main > div", ["labels"] = new JsonArray() };
        Answer(session, request => request.Scoped
            ? (request.Kind == "role" ? [Target] : [Target, "node-9"])
            : request.Value.Contains("panel") ? ["node-3"] : request.Value.Contains("Sign in") || request.Value == "#login" ? [] : [Target, "node-9"]);

        string statement = await RecordClickAsync(driver, session, page, Facts(), [form, panel], [Target, "node-2", "node-3"]);

        Assert.Equal("await page.GetByTestId(\"panel\").GetByRole(\"button\").ClickAsync();", statement);
    }

    [Fact]
    public async Task AncestorsThatAreNotFoundAloneOrDoNotNarrowTheSearchAreSkipped()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        JsonObject plain = new() { ["testId"] = "row", ["cssPath"] = "section > div", ["labels"] = new JsonArray() };
        JsonObject unnamed = new() { ["role"] = "generic", ["cssPath"] = "#main > div", ["labels"] = new JsonArray() };
        JsonObject side = new() { ["role"] = "region", ["name"] = string.Empty, ["cssPath"] = "#side", ["labels"] = new JsonArray() };
        Answer(session, request => request.Value == "#side" ? ["node-4"] : [Target, "node-9"]);

        string statement = await RecordClickAsync(driver, session, page, Facts(), [plain, unnamed, side], [Target, "node-2", "node-3", "node-4"]);

        Assert.Equal("await page.GetByTestId(\"save\").Nth(0).ClickAsync();", statement);
    }

    [Fact]
    public async Task ElementTheBrowserNamesOtherwiseIsLocatedByItsCssPath()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind == "css" ? [Target] : []);

        string statement = await RecordClickAsync(driver, session, page, Facts());

        Assert.Equal("await page.Locate(new CssLocator(\"#save\")).ClickAsync();", statement);
    }

    [Fact]
    public async Task ElementGoneFromTheDocumentTheLookupsSeeIsLocatedByItsFirstCandidate()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;

        // The document the lookups now see has another element at the CSS path.
        Answer(session, request => request.Kind == "css" ? ["node-9"] : []);

        string statement = await RecordClickAsync(driver, session, page, Facts());

        Assert.Equal("await page.GetByTestId(\"save\").ClickAsync();", statement);
    }

    [Theory]
    [InlineData("Save the changes you have made to this document before closing it, or they will be lost forever", "Save the changes you have made to this document before closing it, or they will")]
    [InlineData("Unbroken-text-that-runs-on-and-on-without-a-single-space-to-cut-it-at-anywhere-at-all-in-it", "Unbroken-text-that-runs-on-and-on-without-a-single-space-to-cut-it-at-anywhere-a")]
    public async Task LongTextIsCutAndMatchedInPart(string text, string shortened)
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind == "text" ? [Target] : []);

        string statement = await RecordClickAsync(driver, session, page, new JsonObject() { ["text"] = text, ["cssPath"] = "p", ["labels"] = new JsonArray() });

        Assert.Equal($"await page.GetByText(\"{shortened}\").ClickAsync();", statement);
        Assert.DoesNotContain(session.RemoteEnd.CommandsFor("browsingContext.locateNodes"), command => (string?)command["params"]!["locator"]!["matchType"] == "full");
    }

    [Theory]
    [InlineData("alert", "page.GetByRole(\"alert\")")]
    [InlineData("log", "page.GetByRole(\"log\")")]
    [InlineData("marquee", "page.GetByRole(\"marquee\")")]
    [InlineData("status", "page.GetByRole(\"status\")")]
    [InlineData("timer", "page.GetByRole(\"timer\")")]
    [InlineData("paragraph", "page.GetByText(\"Please give your name.\")")]
    public async Task LiveRegionIsFoundByItsRoleBeforeItsText(string role, string expected)
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind is "role" or "text" ? [Target] : []);

        string statement = await RecordClickAsync(driver, session, page, new JsonObject() { ["role"] = role, ["name"] = string.Empty, ["text"] = "Please give your name.", ["cssPath"] = "#problem", ["labels"] = new JsonArray() });

        Assert.Equal($"await {expected}.ClickAsync();", statement);
    }

    [Fact]
    public async Task LiveRegionTheRoleDoesNotFindAloneIsFoundByItsText()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind == "role" ? ["node-9", Target] : request.Kind == "text" ? [Target] : []);

        string statement = await RecordClickAsync(driver, session, page, new JsonObject() { ["role"] = "alert", ["name"] = string.Empty, ["text"] = "Please give your name.", ["cssPath"] = "#problem", ["labels"] = new JsonArray() });

        Assert.Equal("await page.GetByText(\"Please give your name.\").ClickAsync();", statement);
    }

    // The message is asserted in full, since the role does not find the element by it.
    [Fact]
    public async Task TextAssertionOnALiveRegionChecksItsMessage()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind is "role" or "text" ? [Target] : []);
        JsonObject facts = new() { ["role"] = "alert", ["name"] = string.Empty, ["text"] = "Please give your name, a valid email, a membership, agreement to the borrowing rules.", ["cssPath"] = "#problem", ["labels"] = new JsonArray() };

        string statement = await RecordAssertTextAsync(driver, session, page, facts, "Please give your name, a valid email, a membership, agreement to the borrowing rules.");

        Assert.Equal("await Expect(page.GetByRole(\"alert\")).ToContainTextAsync(\"Please give your name, a valid email, a membership, agreement to the borrowing rules.\");", statement);
    }

    [Fact]
    public async Task CandidateTheBrowserCannotResolveIsSkipped()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        session.RemoteEnd.AnswerWith("browsingContext.locateNodes", parameters => (string?)parameters["locator"]!["type"] == "innerText"
            ? FakeResponse.Failure("unsupported operation", "innerText locators are not supported")
            : new FakeResponse(ProtocolJson.Nodes(Target)));

        string statement = await RecordClickAsync(driver, session, page, new JsonObject() { ["text"] = "Go", ["role"] = "button", ["name"] = string.Empty, ["cssPath"] = "#go", ["labels"] = new JsonArray() });

        Assert.Equal("await page.GetByRole(\"button\").ClickAsync();", statement);
    }

    [Fact]
    public async Task ConsecutiveActionsOnOneElementShareItsLocator()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Page second = await page.Browser.NewPageAsync(cancellationToken: TestContext.Current.CancellationToken);
        Answer(session, request => request.Kind == "testId" ? [Target] : []);
        CodeRecording recording = await page.Browser.RecordCodeAsync(cancellationToken: TestContext.Current.CancellationToken);
        string channel = await GetChannelAsync(session);
        TaskCompletionSource settled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        recording.OnStatement.AddObserver(_ => settled.TrySetResult());

        await SendAsync(driver, session, channel, page.Id, Action("fill", Facts(), new JsonField("value", "A")), Target);
        await SendAsync(driver, session, channel, page.Id, Action("fill", Facts(), new JsonField("value", "Ad")), Target);
        await SendAsync(driver, session, channel, page.Id, new JsonObject() { ["kind"] = "mode", ["mode"] = "record" });
        await settled.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        int lookups = session.RemoteEnd.CommandsFor("browsingContext.locateNodes").Count;
        await SendAsync(driver, session, channel, second.Id, Action("fill", Facts(), new JsonField("value", "B")), Target);
        string code = await recording.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, lookups);
        Assert.Equal(2, session.RemoteEnd.CommandsFor("browsingContext.locateNodes").Count);
        Assert.Contains("await page.GetByTestId(\"save\").FillAsync(\"Ad\");\n", code);
        Assert.Contains("await page1.GetByTestId(\"save\").FillAsync(\"B\");\n", code);
        Assert.DoesNotContain("using WebDriverBiDi.BrowsingContext;", code);
    }

    [Fact]
    public async Task PickedLocatorIsTheGeneratedOne()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind == "role+name" ? [Target] : [Target, "node-9"]);
        CodeRecording recording = await page.Browser.RecordCodeAsync(cancellationToken: TestContext.Current.CancellationToken);
        string channel = await GetChannelAsync(session);
        TaskCompletionSource<LocatorPickedEventArgs> picked = new(TaskCreationOptions.RunContinuationsAsynchronously);
        recording.OnLocatorPicked.AddObserver(e => picked.TrySetResult(e));

        await SendAsync(driver, session, channel, page.Id, Action("pick", Facts()), Target);
        LocatorPickedEventArgs pick = await picked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        string code = await recording.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal("page.GetByRole(\"button\", \"Save\")", pick.Code);
        Assert.Equal(page.GetByRole("button", "Save").ToString(), pick.Locator.ToString());
        Assert.DoesNotContain("using WebDriverBiDi.BrowsingContext;", code);
    }

    // An unnamed ancestor, such as one of several list items, is told from the others by its heading.
    [Fact]
    public async Task ElementIsFoundWithinTheAncestorThatHasItsHeading()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        JsonObject item = new() { ["role"] = "listitem", ["name"] = string.Empty, ["headingName"] = "Blue Mug", ["cssPath"] = "ul > li:nth-of-type(2)", ["labels"] = new JsonArray() };
        JsonObject list = new() { ["role"] = "list", ["name"] = string.Empty, ["headingName"] = null, ["cssPath"] = "ul", ["labels"] = new JsonArray() };
        Answer(session, request => request switch
        {
            { Kind: "role", Scoped: false } when request.Value.Contains("listitem") => ["item-1", "item-2"],
            { Kind: "role+name", Scoped: true } when request.Value.Contains("heading") => request.Start == "item-2" ? ["heading-2"] : [],
            { Kind: "role", Scoped: true } => [Target],
            _ => [Target, "node-9"],
        });

        string statement = await RecordClickAsync(driver, session, page, Facts(), [item, list], [Target, "item-2", "list-1"]);

        Assert.Equal("await page.GetByRole(\"listitem\").Filter(has: page.GetByRole(\"heading\", \"Blue Mug\")).GetByRole(\"button\").ClickAsync();", statement);
    }

    // A heading that more than one ancestor has does not tell them apart; the ancestor's own ID is tried next.
    [Fact]
    public async Task AncestorWhoseHeadingIsNotItsAloneIsFoundOtherwise()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        JsonObject item = new() { ["role"] = "listitem", ["name"] = string.Empty, ["headingName"] = "Mug", ["cssPath"] = "#blue-card", ["labels"] = new JsonArray() };
        Answer(session, request => request switch
        {
            { Kind: "role", Scoped: false } when request.Value.Contains("listitem") => ["item-1", "item-2"],
            { Kind: "role+name", Scoped: true } when request.Value.Contains("heading") => ["heading-of-" + request.Start],
            { Kind: "css", Scoped: false } when request.Value == "#blue-card" => ["item-2"],
            { Kind: "role", Scoped: true } => [Target],
            _ => [Target, "node-9"],
        });

        string statement = await RecordClickAsync(driver, session, page, Facts(), [item], [Target, "item-2"]);

        Assert.Equal("await page.Locate(new CssLocator(\"#blue-card\")).GetByRole(\"button\").ClickAsync();", statement);
    }

    // Text the locator already finds the element by is not asserted again.
    [Theory]
    [InlineData("text", "Save now", "Save now", "page.GetByText(\"Save now\")", "ToBeVisibleAsync()")]
    [InlineData("text", "Save now", "now", "page.GetByText(\"Save now\")", "ToBeVisibleAsync()")]
    [InlineData("text", "Save now", "Save now!", "page.GetByText(\"Save now\")", "ToContainTextAsync(\"Save now!\")")]
    [InlineData("role+name", "Save now", "Save now", "page.GetByRole(\"button\", \"Save now\")", "ToBeVisibleAsync()")]
    [InlineData("role+name", "Save", "Save", "page.GetByRole(\"button\", \"Save\")", "ToContainTextAsync(\"Save\")")]
    [InlineData("testId", "Save", "Save now", "page.GetByTestId(\"save\")", "ToContainTextAsync(\"Save now\")")]
    public async Task TextAssertionOnTextTheLocatorMatchesChecksVisibility(string kind, string name, string text, string locator, string call)
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind == kind && !request.Exact == (kind == "text") ? [Target] : [Target, "node-9"]);
        JsonObject facts = Facts();
        facts["name"] = name;
        if (kind != "testId")
        {
            facts.Remove("testId");
        }

        string statement = await RecordAssertTextAsync(driver, session, page, facts, text);

        Assert.Equal($"await Expect({locator}).{call};", statement);
    }

    [Theory]
    [InlineData(false, "page.GetByText(\"Save now\").Nth(1)")]
    [InlineData(true, "page.GetByTestId(\"panel\").GetByText(\"Save now\")")]
    public async Task TextAssertionKeepsTheMatchedTextOfAnIndexedOrScopedLocator(bool scoped, string locator)
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        JsonObject facts = Facts();
        facts.Remove("testId");
        facts["name"] = "Other";
        JsonObject panel = new() { ["testId"] = "panel", ["role"] = "generic", ["cssPath"] = "#main > div", ["labels"] = new JsonArray() };
        Answer(session, request => request.Scoped
            ? (request.Kind == "text" && !request.Exact ? [Target] : [])
            : request.Value.Contains("panel") ? ["node-3"] : request.Kind == "text" && !request.Exact ? ["node-9", Target] : []);

        string statement = scoped
            ? await RecordAssertTextAsync(driver, session, page, facts, "Save now", [panel], [Target, "node-3"])
            : await RecordAssertTextAsync(driver, session, page, facts, "Save now");

        Assert.Equal($"await Expect({locator}).ToBeVisibleAsync();", statement);
    }

    // An action reported before a navigation the library starts is recorded first, so that the lookups for its
    // locator are not sent while the page navigates, even before any of them has been sent.
    [Fact]
    public async Task NavigationWaitsForTheActionsReportedBeforeIt()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        Answer(session, request => request.Kind == "label" && !request.Exact ? [Target] : [Target, "node-9"]);
        CodeRecording recording = await page.Browser.RecordCodeAsync(cancellationToken: TestContext.Current.CancellationToken);
        string channel = await GetChannelAsync(session);
        JsonObject facts = new() { ["labels"] = new JsonArray("Email"), ["cssPath"] = "#email", ["id"] = null };
        JsonObject click = Action("click", facts, new JsonField("button", "left"), new JsonField("clickCount", 1), new JsonField("modifiers", new JsonArray()));
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        session.RemoteEnd.HoldAnswers("script.callFunction", release.Task);

        await SendAsync(driver, session, channel, page.Id, click, [Target]);
        Task<string> reload = page.ReloadAsync(ReadinessState.None, cancellationToken: TestContext.Current.CancellationToken);
        await driver.BrowsingContext.GetTreeAsync(new GetTreeCommandParameters(), cancellationToken: TestContext.Current.CancellationToken);
        int reloadsWhileRecording = session.RemoteEnd.CommandsFor("browsingContext.reload").Count;
        release.SetResult();
        await reload;
        string code = await recording.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, reloadsWhileRecording);
        Assert.Contains("await page.GetByLabel(\"Email\").ClickAsync();\nawait page.ReloadAsync();", code);
    }

    // A page behind another does not answer a lookup in its accessibility tree, and the recording leaves it there, so
    // its first role candidate is written unconfirmed.
    [Fact]
    public async Task RoleInAPageBehindAnotherIsTakenUnconfirmed()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        await page.Browser.NewPageAsync(cancellationToken: TestContext.Current.CancellationToken);
        Answer(session, request => request.Kind == "testId" ? [] : [Target]);

        string statement = await RecordClickAsync(driver, session, page, Facts());

        Assert.Equal("await page.GetByRole(\"button\", \"Save\").ClickAsync();", statement);
        Assert.DoesNotContain(session.RemoteEnd.CommandsFor("browsingContext.locateNodes"), command => (string?)command["params"]!["locator"]!["type"] == "accessibility");
        Assert.Empty(session.RemoteEnd.CommandsFor("browsingContext.activate"));
    }

    // Only a page known to be behind another is left unsearched: one open before the group connected may be in front.
    [Fact]
    public async Task RoleInAPageWhosePlaceIsUnknownIsLookedUp()
    {
        (BiDiDriver driver, FakeSession session) = await FakeSession.ConnectAsync();
        await using BiDiDriver ownedDriver = driver;
        FakeContext existing = session.AddContext();
        BrowserGroup group = await BrowserGroup.ConnectAsync(driver, new DramaturgeOptions() { NavigationTimeout = TimeSpan.FromSeconds(5) }, TestContext.Current.CancellationToken);
        Page page = group.DefaultBrowser.Pages.Single(candidate => candidate.Id == existing.Id);
        Answer(session, request => request.Kind == "role+name" ? [Target] : []);

        string statement = await RecordClickAsync(driver, session, page, Facts());

        Assert.Equal("await page.GetByRole(\"button\", \"Save\").ClickAsync();", statement);
        Assert.Contains(session.RemoteEnd.CommandsFor("browsingContext.locateNodes"), command => (string?)command["params"]!["locator"]!["type"] == "accessibility");
    }

    [Fact]
    public async Task AncestorsRoleInAPageBehindAnotherIsNotLookedUp()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync();
        await using BiDiDriver ownedDriver = driver;
        await page.Browser.NewPageAsync(cancellationToken: TestContext.Current.CancellationToken);
        JsonObject form = new() { ["role"] = "form", ["name"] = "Sign in", ["cssPath"] = "#login", ["labels"] = new JsonArray() };
        JsonObject panel = new() { ["testId"] = "panel", ["role"] = "generic", ["cssPath"] = "#main > div", ["labels"] = new JsonArray() };
        Answer(session, request => request.Scoped ? [Target] : request.Value.Contains("panel") ? ["node-3"] : [Target, "node-9"]);

        string statement = await RecordClickAsync(driver, session, page, new JsonObject() { ["text"] = "Save now", ["cssPath"] = "#main > div > p", ["labels"] = new JsonArray() }, [form, panel], [Target, "node-2", "node-3"]);

        Assert.Equal("await page.GetByTestId(\"panel\").GetByText(\"Save now\").ClickAsync();", statement);
        Assert.DoesNotContain(session.RemoteEnd.CommandsFor("browsingContext.locateNodes"), command => (string?)command["params"]!["locator"]!["type"] == "accessibility");
    }

    // A popup goes in front of its opener, whose accessibility tree is then not searched, so it ends the opener's
    // lookups in flight rather than leave the recording waiting for an answer that, in Chrome, never comes.
    [Fact]
    public async Task PopupEndsItsOpenersLookupsInFlight()
    {
        (BiDiDriver driver, FakeSession session, Page page) = await OpenPageAsync(TimeSpan.FromHours(1));
        await using BiDiDriver ownedDriver = driver;
        Answer(session, _ => [Target]);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        session.RemoteEnd.HoldAnswers("browsingContext.locateNodes", release.Task);
        CodeRecording recording = await page.Browser.RecordCodeAsync(cancellationToken: TestContext.Current.CancellationToken);
        string channel = await GetChannelAsync(session);
        JsonObject click = Action("click", new JsonObject() { ["role"] = "button", ["name"] = "Open", ["cssPath"] = "#open", ["labels"] = new JsonArray() }, new JsonField("button", "left"), new JsonField("clickCount", 1), new JsonField("modifiers", new JsonArray()));

        await SendAsync(driver, session, channel, page.Id, click, Target);
        await session.RemoteEnd.WaitForCommandAsync("browsingContext.locateNodes");
        await session.RemoteEnd.RaiseEventAsync("browsingContext.contextCreated", new JsonObject() { ["context"] = "popup-1", ["clientWindow"] = "window-1", ["url"] = "about:blank", ["userContext"] = "default", ["children"] = null, ["parent"] = null, ["originalOpener"] = page.Id });

        // An answer comes after the events sent before it, so once one has come, the popup has been handled.
        await driver.BrowsingContext.GetTreeAsync(new GetTreeCommandParameters(), cancellationToken: TestContext.Current.CancellationToken);
        string code = await recording.StopAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        bool answeredFirst = release.Task.IsCompleted;
        release.SetResult();

        Assert.False(answeredFirst);
        Assert.Contains("page.GetByRole(\"button\", \"Open\").ClickAsync()", code);
    }

    private static JsonObject Facts()
    {
        return new JsonObject()
        {
            ["testId"] = "save",
            ["role"] = "button",
            ["name"] = "Save",
            ["labels"] = new JsonArray("Email", string.Empty),
            ["placeholder"] = "you@example.com",
            ["alt"] = "Logo",
            ["title"] = "Tip",
            ["text"] = "Save now",
            ["cssPath"] = "#save",
            ["id"] = null,
        };
    }

    // Answers each lookup with the shared IDs of the elements it finds.
    private static void Answer(FakeSession session, Func<Request, string[]> find)
    {
        session.RemoteEnd.AnswerWith("browsingContext.locateNodes", parameters => ProtocolJson.Nodes(find(Classify(parameters))));
        session.RemoteEnd.AnswerWith("script.callFunction", parameters =>
        {
            string function = (string)parameters["functionDeclaration"]!;
            JsonArray arguments = parameters["arguments"]!.AsArray();
            if (function.Contains("findElementsByLabel"))
            {
                Request request = new("label", (bool)arguments[1]!["value"]!, arguments.Count > 2, (string)arguments[0]!["value"]!);
                return new FakeResponse(ProtocolJson.Success(new JsonObject() { ["type"] = "array", ["value"] = ProtocolJson.Nodes(find(request))["nodes"]!.DeepClone() }));
            }

            return new FakeResponse(ProtocolJson.Success(new JsonObject() { ["type"] = "undefined" }));
        });
    }

    private static Request Classify(JsonObject parameters)
    {
        JsonObject locator = parameters["locator"]!.AsObject();
        bool scoped = parameters["startNodes"] is JsonArray { Count: > 0 };
        string? start = scoped ? (string?)parameters["startNodes"]![0]!["sharedId"] : null;
        switch ((string)locator["type"]!)
        {
            case "accessibility":
                return new(locator["value"]!["name"] is null ? "role" : "role+name", true, scoped, locator["value"]!.ToJsonString()) { Start = start };
            case "innerText":
                return new("text", (string?)locator["matchType"] == "full", scoped, (string)locator["value"]!);
            default:
                string selector = (string)locator["value"]!;
                string kind = selector.StartsWith("[data-testid", StringComparison.Ordinal) ? "testId"
                    : selector.StartsWith("[placeholder", StringComparison.Ordinal) ? "placeholder"
                    : selector.StartsWith("[alt", StringComparison.Ordinal) ? "alt"
                    : selector.StartsWith("[title", StringComparison.Ordinal) ? "title"
                    : "css";
                return new(kind, !selector.EndsWith(" i]", StringComparison.Ordinal), scoped, selector);
        }
    }

    private static async Task<string> RecordClickAsync(BiDiDriver driver, FakeSession session, Page page, JsonObject facts, JsonObject[]? ancestors = null, string[]? elementIds = null)
    {
        CodeRecording recording = await page.Browser.RecordCodeAsync(cancellationToken: TestContext.Current.CancellationToken);
        string channel = await GetChannelAsync(session);
        JsonObject click = Action("click", facts, new JsonField("button", "left"), new JsonField("clickCount", 1), new JsonField("modifiers", new JsonArray()));
        click["ancestors"] = new JsonArray([.. (ancestors ?? []).Select(ancestor => (JsonNode)ancestor)]);
        await SendAsync(driver, session, channel, page.Id, click, elementIds ?? [Target]);
        string code = await recording.StopAsync(TestContext.Current.CancellationToken);
        return code.Split('\n').Single(line => line.Contains("ClickAsync"));
    }

    private static async Task<string> RecordAssertTextAsync(BiDiDriver driver, FakeSession session, Page page, JsonObject facts, string text, JsonObject[]? ancestors = null, string[]? elementIds = null)
    {
        CodeRecording recording = await page.Browser.RecordCodeAsync(cancellationToken: TestContext.Current.CancellationToken);
        string channel = await GetChannelAsync(session);
        JsonObject assertion = Action("assertText", facts, new JsonField("text", text));
        assertion["ancestors"] = new JsonArray([.. (ancestors ?? []).Select(ancestor => (JsonNode)ancestor)]);
        await SendAsync(driver, session, channel, page.Id, assertion, elementIds ?? [Target]);
        string code = await recording.StopAsync(TestContext.Current.CancellationToken);
        return code.Split('\n').Single(line => line.Contains("Expect("));
    }

    private static async Task<OpenedPage> OpenPageAsync(TimeSpan? navigationTimeout = null)
    {
        (BiDiDriver driver, FakeSession session) = await FakeSession.ConnectAsync();
        BrowserGroup group = await BrowserGroup.ConnectAsync(driver, new DramaturgeOptions() { NavigationTimeout = navigationTimeout ?? TimeSpan.FromSeconds(5) }, TestContext.Current.CancellationToken);
        Page page = await group.DefaultBrowser.NewPageAsync(cancellationToken: TestContext.Current.CancellationToken);
        return new OpenedPage(driver, session, page);
    }

    private static JsonObject Action(string kind, JsonObject facts, params JsonField[] details)
    {
        JsonObject action = new() { ["kind"] = kind, ["target"] = facts, ["ancestors"] = new JsonArray() };
        foreach ((string name, JsonNode value) in details)
        {
            action[name] = value;
        }

        return action;
    }

    // A lookup the recording made: the kind of locator, whether it matches exactly, whether it searches within other
    // elements, and its value, and, for a role lookup within other elements, the first of them.
    private sealed record Request(string Kind, bool Exact, bool Scoped, string Value)
    {
        public string? Start { get; init; }
    }
}
