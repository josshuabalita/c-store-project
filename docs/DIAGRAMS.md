# Diagrams

Pictures of how the system works. The names in the pictures match the code, so you can search the repo for any box.

## 1. How a query runs

Start here. Think of a column of numbers that has been shrunk to save space. The system cuts it into pieces called
blocks. For each block, the code asks "what kind of block are you?" and then takes one of two paths.

- Direct (setup 4): use what the block already knows. If the block says "I am the number 5, repeated 1,000 times", a
  sum is just 5 x 1,000. Nothing needs unpacking.
- Eager (setup 3): unpack the block into every single number first, then work through them one by one.

Comparing these two paths is the whole experiment.

![Query sequence flow](images/sequence-query-flow.png)

## 2. The choice made for every block

The same idea as a simple choice. The only difference between setups 3 and 4 is whether the shortcut is allowed.

![Block decision flow](images/block-decision-flow.png)

## 3. The big picture

Four steps: take the taxi data, store it as shrunk column files, run the queries, then measure and report. Everything
is built except the dictionary and bit-vector ways of shrinking data.

![System architecture](images/system-architecture.png)

## 4. The experiment

We run the same queries four ways on the same data: a row store, plain columns, shrunk columns unpacked first, and
shrunk columns used as they are. All four must give the same answer. If they don't, the timings mean nothing.

![Experiment configurations](images/experiment-configurations.png)

## 5. How a full run goes

The whole program in six numbered steps, using plain names. The benchmark saves each column as a file. Then for every query it
asks one setup to run it, and that setup opens only the columns it needs, does the work, and hands back the answer and
how many bytes it read. At the end it checks that all four setups agree before saving anything.

![How a full run goes](images/how-a-run-goes.png)

## See also

- [README](../README.md) for what is built and how to run it
- [REPORT_GUIDE.md](REPORT_GUIDE.md) for the report and our results
