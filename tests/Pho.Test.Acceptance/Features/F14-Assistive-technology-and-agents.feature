Feature: F14 — Operable by assistive technology and browser agents
  The admin interface can be understood and operated without seeing it: by a screen reader, from
  the keyboard, or by an AI agent driving a browser for a test author. Every control says what it
  is, the stub tree says how it is structured, outcomes are written out and announced, and nothing
  on the page is addressed to agents behind the person's back.

  Rule: Every control has a name

    Scenario: Every field and button on the stubs screen, in the tree and in the editor has a name
      Given these groups:
        | name   |
        | Orders |
      And these stubs:
        | name   | path    | group  |
        | Refund | /refund | Orders |
      And the stub "Refund" has a header rule "Authorization" equals "Basic dTpw"
      And the stub "Refund" has a query parameter rule "page" equals "1"
      And the stub "Refund" has a body rule contains "amount"
      And the stub "Refund" has a response header "Content-Type" set to "application/json"
      And I am on the stubs screen
      And the whole tree is expanded
      When I select "Refund"
      Then the editor shows the stub "Refund"
      And every field and button on the stubs screen has a name

  Scenario: The group rename form has named fields and buttons
    Given these groups:
      | name   |
      | Orders |
    And I am on the stubs screen
    When I start renaming the group "Orders"
    Then every field and button on the stubs screen has a name

    Scenario: Every field and button on the received-requests view has a name
      Given a client has called GET /orders
      When I open the received-requests view
      And I open the details of "GET /orders"
      Then every field and button on the received-requests view has a name

    Scenario: Every field, button and link on the served pages has a name
      Given Pho is running
      Then every field, button and link on every served page has a name

  Rule: The stub tree describes its structure

    Background:
      Given these groups:
        | name   | parent |
        | Shop   |        |
        | Cart   | Shop   |
        | Empty  |        |
      And these stubs:
        | name    | path     | group |
        | Basket  | /basket  | Cart  |
        | Loose   | /loose   |       |
      And I am on the stubs screen

    Scenario: The tree reports each row's level, expanded state and selection
      When I expand all groups
      And I select "Basket"
      Then the tree describes its rows as:
        | row    | level | expanded | selected |
        | Empty  | 1     |          | no       |
        | Shop   | 1     | yes      | no       |
        | Cart   | 2     | yes      | no       |
        | Basket | 3     |          | yes      |
        | Loose  | 1     |          | no       |

    Scenario: Collapsing a group is reported
      When I collapse all groups
      Then the tree describes its rows as:
        | row   | level | expanded | selected |
        | Empty | 1     |          | no       |
        | Shop  | 1     | no       | no       |
        | Loose | 1     |          | no       |

    Scenario: The tree tells assistive technology which row the keyboard is on
      When I select "Loose"
      Then the tree reports "Loose" as the row the keyboard is on

  Rule: Outcomes are written out and announced

    Background:
      Given these stubs:
        | name  | path   |
        | Ping  | /ping  |
        | Pong  | /pong  |
      And I am on the stubs screen

    Scenario: Saving is announced
      When I select "Ping"
      And I set the path to "/pong"
      And I save the stub
      Then the screen announces "Saved 'Ping'."

    Scenario: A refused save is announced and its reasons are read out
      When I select "Ping"
      And I clear the path
      And I save the stub
      Then the screen announces "Not saved: 1 problem to fix."
      And the editor's messages are read out as soon as they appear

    Scenario: The same outcome twice is announced twice
      When I select "Ping"
      And I set the path to "/one"
      And I save the stub
      And I set the path to "/two"
      And I save the stub
      And I undo
      Then the screen announces "Undone."
      When I undo
      Then the screen announces "Undone." again

    Scenario: Opening another stub clears the previous outcome
      When I select "Ping"
      And I set the path to "/ping2"
      And I save the stub
      And I select "Pong"
      Then the screen announces nothing

    Scenario: Undo and redo are announced
      When I select "Ping"
      And I set the path to "/pong"
      And I save the stub
      And I undo
      Then the screen announces "Undone."
      When I redo
      Then the screen announces "Redone."

    Scenario: A failed import is announced
      When I import a file that is not JSON, choosing replace-all
      Then the import error is read out as soon as it appears
      And the failure is announced only once

  Rule: Each view says where you are

    Scenario Outline: The page title names the view
      Given Pho is running
      When a browser opens the <view> page
      Then the page title is "<title>"

      Examples:
        | view              | title                    |
        | stubs             | Stubs — Pho              |
        | received-requests | Received requests — Pho  |
        | help              | Help — Pho               |

    Scenario: The page title names the stub being edited
      Given these stubs:
        | name     | path      |
        | Get user | /users/1  |
      And I am on the stubs screen
      When I select "Get user"
      Then the page title is "Edit stub 'Get user' — Pho"

    Scenario: The page title keeps the saved name while the name is being edited
      Given these stubs:
        | name     | path      |
        | Get user | /users/1  |
      And I am on the stubs screen
      When I select "Get user"
      And I set the name to "Fetch user"
      Then the page title is "Edit stub 'Get user' — Pho"

  Rule: Nothing is hidden from the person

    Scenario: No served page carries text the person cannot see
      Given Pho is running
      Then no served page contains hidden text, hidden comments or instructions in its metadata

    Scenario: The stubs screen in use carries no text the person cannot see
      Given these stubs:
        | name | path  |
        | Ping | /ping |
      And I am on the stubs screen
      When I select "Ping"
      And I delete the selection
      Then the stubs screen, with the editor and the delete confirmation open, contains no hidden text
