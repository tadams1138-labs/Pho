Feature: F15 — Built-in help
  The admin interface explains what its screens cannot show on their own, for people and for AI
  agents alike. The same help is published in a form agents look for by convention, and it points
  agents that need to do bulk or scripted work to the agent interface.

  Scenario: Every screen links to the help
    Given Pho is running
    Then every served page links to the help

  Scenario: The help explains what the screens do not
    Given Pho is running
    When I open the help page
    Then the help covers:
      | topic                                 |
      | Stubs and groups                      |
      | How a request is matched              |
      | Case sensitivity                      |
      | Stubs have no priority                |
      | Undo and redo                         |
      | Received requests                     |
      | Export and import                     |
      | The admin interface and the mock surface |
      | Agent interface                       |

  Scenario: Agents can read the same help in their conventional place
    Given Pho is running
    When an agent reads the help published for agents
    Then the help for agents is plain Markdown text
    And agents are told not to keep a stale copy
    And it has the same content as the help page

  Scenario: The help names the agent interface relative to where Pho is served
    Given Pho is running
    When an agent reads the help published for agents
    Then the help names the agent interface at "http://localhost:8931/mcp"
    And it says the agent interface is relative to the admin interface's address

  Scenario: Behind a proxy that announces its sub-path, the help follows it
    Given Pho is running
    When an agent reads the help published for agents through a proxy that serves Pho under "/tools/pho"
    Then the help names the agent interface at "http://localhost:8931/tools/pho/mcp"

  Scenario: With a configured sub-path, the help is found and follows it
    Given Pho is configured to be served under the sub-path "tools/pho"
    When an agent reads the help published for agents at "/tools/pho"
    Then the help names the agent interface at "http://localhost:8931/tools/pho/mcp"

  Scenario: The help page shows the agent interface's full address
    Given Pho is running
    When I open the help page
    Then the help page shows the agent interface at "http://localhost:8931/mcp"

  Scenario: The help is never served on the mock surface
    Given no stubs exist
    When a client asks the mock surface for the help published for agents
    Then the caller is told that no stub matched
