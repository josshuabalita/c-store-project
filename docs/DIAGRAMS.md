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

The big picture in four steps. Everything is built except the dictionary and bit-vector encoders. See the
[README](../README.md) for who builds those.

![System architecture](images/system-architecture.png)

## 4. The experiment

Four configurations over the same sorted data. If answers differ, the timings mean nothing. Setups 3 and 4 use
whichever encoders we manage to build.

![Experiment configurations](images/experiment-configurations.png)

## 5. How the code connects

One benchmark run from start to finish, using the real class names. Setup writes the files once. Each query then opens
only the column files it needs, hands the blocks to the operators, and all four configurations must agree.

![How the code connects](images/code-sequence.png)

## See also

- [README](../README.md) for status and run steps.
- [REPORT_GUIDE.md](REPORT_GUIDE.md): reuse these pictures in the report.
