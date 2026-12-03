# Diagrams

Pictures of how the system works, plus the rules we follow when drawing more. Names in the diagrams match the code
(`ICompressionBlock`, `IsOneValue`, `AsArray()`), so you can search the repo for any box.

## 1. How a query runs (sequence)

Read this first. One query, one column. The **Block** is a piece of a shrunk column (`ICompressionBlock`).
The **Operator** is the code doing the work (filter, SUM, GROUP BY). For each block it asks "what are you?" and then
takes one of two paths.

- **Operate on compressed (configuration 4):** the operator checks the block's properties and uses `StartValue`, `Size`
  and positions directly. A SUM over a run of equal values becomes `value x Size`.
- **Eager or no shortcut (configuration 3):** the operator calls `AsArray()` and processes every row.

Comparing these two paths is the experiment.

![Query sequence flow](images/sequence-query-flow.png)

## 2. The decision made for every block

The same idea without the participants. The only difference between configurations 3 and 4 is whether the left branch
is allowed.

![Block decision flow](images/block-decision-flow.png)

## 3. System architecture

The big picture in four steps. Not every part is built yet. See the README for what is done and
[OWNERSHIP.md](OWNERSHIP.md) for who builds the rest.

![System architecture](images/system-architecture.png)

## 4. The experiment

Four configurations over the same sorted data. If answers differ, the timings mean nothing. Setups 3 and 4 use
whichever encoders we manage to build (see the extras in [OWNERSHIP.md](OWNERSHIP.md)).

![Experiment configurations](images/experiment-configurations.png)

## Drawing rules

1. One diagram answers one question.
2. Sequence diagram for who calls whom, flowchart for decisions. Don't mix them.
3. Use the same names as the code.
4. Put a verb on every arrow.
5. Show the case where it goes wrong too (no shortcut, answers don't match).
6. About 10 boxes at most. Split it if it grows.
7. Flow one way, top to bottom or left to right.
8. Number the steps in a sequence so reviews can say "step 6".
9. Don't rely on colour alone. It should still make sense in black and white.
10. Update the picture in the same pull request that changes the behaviour.

## See also

- [README](../README.md) for status and run steps.
- [DEVELOPING.md](DEVELOPING.md) for the code behind the block flow.
- [REPORT_GUIDE.md](REPORT_GUIDE.md): reuse these pictures in the report.
