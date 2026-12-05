# Feature: two tests that fail under full-suite load (#618, #619)

## Goal

Two tests fail now and then in full solution runs, and pass alone. Make both independent of how busy the machine is,
so a red full run means a real failure.

## Causes found

- **#618, `AnthropicChatClientFactoryTests.AnAddressThatCannotBeReached_IsSaidSo`.** Listing models has a 15-second
  deadline on the wall clock (`ListTimeout`). Retries are already off and the fake server fails at once, but the
  first call into the SDK starts cold (measured 6.4 s straight after a build, 0.1–0.2 s warm). Under a full suite's
  load that start passes 15 s, and the result is "did not answer in time" instead of "could not be reached". The
  OpenAI factory has the same deadline, and its test of the same name is exposed the same way. The too-slow answer
  itself has no test in either.
- **#619, `SupportAssistantLimitViewTests.ATeamLimitOfNone_IsKeptAsNone_WhenEdited`.** Not the save: the view's first
  load. bUnit's `WaitFor…` gives up after one second by default. A view's first render and load take 1.0–2.5 s cold
  even on an idle machine (15–90 ms warm), and this test is often first in its class, so it is a coin toss alone and
  fails under load. The same cause fails other tests at random (`TeamEntryStepUpRenderTests`, `InviteViewOutcomeTests`,
  more of `SupportAssistantLimitViewTests`). Reproduced: six copies of the Blazor tests at once gave 5–9 such failures
  per round. Raising the thread-pool minimum did not help, so it is not thread starvation. (The issue's "7 s even when
  it passes" was wrong: it passes in milliseconds warm; 4.7–9.6 s were the failing runs.)

## Scope

- Both AI factories take a `TimeProvider` (optional, the system clock by default; the registration passes one when
  the host registered it) and set the list deadline on it. Their tests use a clock that moves only when told, so no
  deadline passes because the machine is busy; a new test per factory advances it to show the too-slow answer.
- The Blazor test assembly sets bUnit's default wait to 10 seconds, once, before any test (a module initializer). A
  wait still ends as soon as its condition holds.

## Acceptance criteria

- The unreachable-address tests pass however long the SDK takes to start.
- A provider that does not answer within the list deadline is reported as too slow, in a test that takes no real time.
- Six copies of the Blazor tests at once: no canceled waits (measured before: 5–9 per round).
- Full test suite passes.

## Done when

The criteria above are met, the PR is merged, and #618 and #619 are closed through it.
