# Dramaturge

Two skills for browser automation and browser tests in C# with [Dramaturge](https://github.com/webdriverbidi-net/dramaturge), an open-source .NET library built on the W3C WebDriver BiDi protocol.

- **`dramaturge`** guides Claude in writing, reviewing, and debugging code that uses Dramaturge: launching Chrome, Firefox, or Edge, choosing locators that last, acting without sleeps, checking pages with retrying assertions, mocking the network, and setting up tests in xUnit, NUnit, MSTest, or TUnit.
- **`dramaturge-session`** guides Claude in driving a live Chrome or Firefox browser with the `dramaturge` command-line tool: opening a page, reading its accessibility snapshot, acting on its elements, checking the result, and exporting the steps as a C# test.

## Things to Ask

- "Write an xUnit test with Dramaturge that signs in at https://localhost:5001/login and checks that the dashboard opens."
- "Review the Dramaturge tests in this project for sleeps, fragile locators, and assertions that don't retry."
- "Open https://localhost:5001 with the dramaturge tool, add an item to the cart, check the total, and export the steps as an NUnit test."

## Installing in Claude Code

```text
/plugin install dramaturge --marketplace webdriverbidi-net/dramaturge
```

## What You Need

Claude can write and review code with the `dramaturge` skill in chat, Cowork, or Claude Code. Running that code, or driving a browser, needs a shell on a machine with .NET and a browser's system requirements, as in Claude Code. The `dramaturge-session` skill also needs the command-line tool, which you install once:

```bash
dotnet tool install --global Dramaturge.Tool
```

## What It Runs and Fetches

The plugin is Markdown only. It has no hooks, scripts, or MCP servers, and it collects no data. When you ask for something that needs them, Claude may:

- add the Dramaturge packages to your project, or install the command-line tool, from [nuget.org](https://www.nuget.org/packages/Dramaturge);
- run the `dramaturge` tool or your tests, which download Chrome for Testing from Google or Firefox from Mozilla the first time a browser is needed, and keep it in a cache on your machine;
- open the pages you name in that browser, which loads whatever those pages load;
- read Dramaturge's [documentation](https://webdriverbidi-net.github.io/dramaturge/).

What the tool reads from a page, including text typed into its fields, becomes part of your conversation with Claude. Use test accounts rather than real credentials. A session can be limited to the sites you choose with `--allow-origin`.

## Help

See [Using with Coding Agents](https://webdriverbidi-net.github.io/dramaturge/articles/coding-agents.html) and [Driving a Browser from an Agent](https://webdriverbidi-net.github.io/dramaturge/articles/driving-a-browser.html). Report problems at [GitHub Issues](https://github.com/webdriverbidi-net/dramaturge/issues).

Dramaturge is at 0.0.x, so any release may change its API. It is available under the MIT license.
