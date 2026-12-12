# Pho help

Pho is a mock web service: a stand-in for the real web services your software calls while it is
being tested. You define **stubs** here, in the admin interface; the system under test sends its
ordinary HTTP requests to Pho's mock surface and gets the responses you configured. Pho records
every request it receives there, so you can check what was called.

This page is also published as plain Markdown at [llms.txt](llms.txt), the address AI agents look
for by convention. Both are generated from the same text.

## The admin interface and the mock surface

Pho has two separate surfaces, each at its own address:

- The **admin interface** — this site: the [Stubs](./) screen, the
  [Received requests](received) screen, this help, the configuration download and the agent
  interface.
- The **mock surface** — where the system under test sends its requests. Every request that
  arrives there is mock traffic: it is matched against the stubs and recorded, whatever its path.
  A stub can therefore use any path, including paths the admin interface uses for its own pages.

Ask whoever runs Pho for the mock surface's address; by default it is the admin address with the
port 8932 instead of 8931.

## Stubs and groups

- A **stub** is one rule: "when a request looks like *this*, respond with *that*". It has a name,
  an optional description, an enabled switch, matching rules and a response (status, headers and
  body).
- A stub saved with a blank name is named after what it matches, for example `GET /users/1`.
- A **disabled** stub is kept and can still be edited, but it is ignored when requests are matched.
- A **group** is a folder for stubs and other groups, nested to any depth. Groups only organize
  the tree: they never change what a stub matches. Deleting a group deletes everything inside it.
- Move stubs and groups by dragging them in the tree, or select them and use **Move selected to**
  in the toolbar.

## How a request is matched

A stub matches a request only when **all** of its rules match:

- **Method** — one method, or ANY for every method.
- **Path** — Exact (character for character), Wildcard (`*` or `{name}` stands for one or
  more characters within one path segment) or Regular expression. The query string is not part of the path.
- **Query parameter rules** and **header rules** — each names a parameter or header and gives a
  value rule. A stub with no rules of a kind accepts any value.
- **Body rule** — an optional value rule applied to the raw request body as text.

The value rules are **EQUALS**, **CONTAINS**, **REGEX**, **PRESENT** (exists, whatever its value)
and **ABSENT** (does not exist). A missing value never satisfies EQUALS, CONTAINS or REGEX.

For HTTP Basic authentication, the **Basic auth** helper inside the header rules builds the
Authorization rule from a user id and a password.

## Case sensitivity

- **Header names** are always compared without regard to case.
- **Values** — paths, parameter names and values, header values and bodies — are compared
  case-sensitively by default.
- **Ignore case** on an EQUALS or CONTAINS rule compares that rule's value without regard to case.
  A REGEX rule states its own case handling, for example with `(?i)`.

## Stubs have no priority

Stubs have no priority or order. Exactly one enabled stub should match each request:

- One match: Pho returns that stub's status, headers and body.
- No match: Pho returns 404 with a short message saying that no stub matched.
- **Two or more enabled matches are an error**: Pho returns 500 naming the stubs, logs the error
  and flags the request as ambiguous in [Received requests](received). Pho never picks one for
  you; disable or change stubs until only one matches.

To switch an endpoint between alternative responses, keep one stub per response and enable only
the one you want.

## Undo and redo

Every change to the configuration — saving, duplicating, deleting, moving, enabling or disabling,
adding a group, importing — is one step in a single history of the **whole configuration**, not
of one stub. **Undo** and **Redo** step through that history, whoever made the change, and a
deleted group comes back with everything that was inside it. Making a new change after undoing
discards the steps you undid.

## Received requests

The [Received requests](received) screen lists every request that arrived on the mock surface,
newest first, with the time received (UTC), method, path, outcome and the status Pho returned.
Filter by method or by part of the path, choose the page size, and open a request's details to
see its query string, every header and the whole body exactly as received. Requests are kept for
a limited time (24 hours by default). Clearing the log does not affect undo and redo.

## Export and import

- **Export** downloads the whole configuration — every stub and the group tree — as one JSON file.
  It contains no received requests and no history.
- **Import** reads such a file. Choose the mode first: **Replace all** makes the configuration
  exactly the file's contents; **Merge** adds the file's stubs and groups and replaces those with
  the same identity. An import is one step that can be undone. A file that is not a valid Pho
  export is refused and nothing changes.

## Agent interface

Pho offers an agent interface for AI agents that speak the Model Context Protocol (MCP). It does
everything this admin interface does — stubs, groups, history, received requests, export and
import — and suits bulk or scripted work better than driving these screens.

Its address is `mcp`, relative to the admin interface's address (the address of this page's
site). Here that is: `{{BASE_URL}}mcp`

Connect an MCP client to it using the Streamable HTTP transport; no credentials are needed. An
open admin page does not refresh by itself when an agent changes the configuration; it shows the
change on its next action or when reopened.
