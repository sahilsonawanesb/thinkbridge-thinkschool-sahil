# AI Reflection – Piece 4

## Experience with AI Coding Tools

During this task, I used Claude Code and GitHub Copilot to understand how AI tools can support software development.

## Claude Code:
First, I used Claude Code for refactoring the promotion logic in the Orders API. Earlier, the application used a switch statement to handle different promotion types, such as percentage discounts, fixed amount discounts, and free shipping. Claude Code helped refactor this logic using the Strategy Pattern. It created separate strategy classes and an interface for handling different promotion types. I learned how this approach improves separation of concerns and makes the application easier to extend and test.

## Github Copilot
NI used GitHub Copilot to generate unit tests from comments describing the expected behaviour. It generated tests for negative quantity, zero quantity, and quantity greater than 100. These tests helped me understand how AI can speed up test creation.


## Takeaway
However, I did not blindly accept the generated code. I reviewed each test, checked the Arrange-Act-Assert structure, verified the test data, inspected the Git diff, and ran the complete test suite. All 13 tests passed.

This task help me to understand that AI tools are useful for reducing repetitive work and suggesting solutions, but they can also produce code that needs review. 

My biggest learning is that AI should be treated as a development assistant, not a replacement for programming knowledge or responsibility.