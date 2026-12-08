# AI Reflection – Piece 4

In this task, I used Claude Code and GitHub Copilot to understand how AI tools can support software development.

## Claude Code:
I used Claude Code for refactoring the promotion logic in the Orders API. Before, the application used a switch statement to handle different promotion types, such as percentage discounts, fixed amount discounts, and free shipping. 
Claude Code helped to refactor this logic using the Strategy Pattern.
it created separate strategy classes and an interface for handling different promotion types. 

## Github Copilot
I used GitHub Copilot to generate unit tests from comments describing the expected behaviour.
Copilot generated tests for negative quantity, zero quantity, and quantity greater than 100. 
This helped me understand how AI can speed up test creation.


## Takeaway
Did not blindly accept the generated code. 
I reviewed each test, verified the test data, inspected the Git diff, and run the complete test suite. All 13 tests passed.

This task help me to understand that AI tools are useful for reducing repetitive work and suggesting solutions, but they can also produce code that needs review. 
