# Tri-Exchange Dual-Pair Arbitrage with Regression Analysis (~2020)

A C# WinForms system that simultaneously monitors **Bithumb, Upbit, and Binance**, evaluating two arbitrage pairs in parallel (Bithumb–Binance, Upbit–Binance), and integrates linear regression to time entries on momentum rather than spreads alone.

> Part of [Cross-Exchange Spot Arbitrage Systems](../README.en.md). See parent README for context.

---

## What It Does

Where [`201901_PROJECT`](../201901_PROJECT/) went vertical (fully automate one pair), this system went horizontal (widen the search space). The thesis: when spreads on any single pair are too thin, you can still make returns by **monitoring more pairs and picking the best one at each moment**.

```
   ┌────────────┐     ┌────────────┐     ┌────────────┐
   │  Bithumb   │     │   Upbit    │     │  Binance   │
   │   (KRW)    │     │   (KRW)    │     │  (USDT)    │
   └─────┬──────┘     └─────┬──────┘     └─────┬──────┘
         │                  │                  │
         │   ┌──────────────┴──────────────┐   │
         └───┤  BB pair: Bithumb ↔ Binance ├───┤
             │  UB pair: Upbit   ↔ Binance │
             └─────────────┬───────────────┘
                           │
                  ┌────────▼────────┐
                  │  SORT_PROCESS   │  ← rank coins by spread
                  ├─────────────────┤
                  │ SELECT_PROCESS  │  ← pick optimal pair+coin
                  ├─────────────────┤
                  │ LINEAR_REGRESS  │  ← momentum check
                  ├─────────────────┤
                  │  TRADE_PROCESS  │  ← execute
                  └─────────────────┘
```

Default mode is simulation (`SIM = true`), which writes spread observations to disk for offline analysis. Live trading is gated.

---

## Design Choices Worth Noting

### 1. Bithumb HMAC-SHA512 authentication implemented from scratch

The `XCoinAPI` class (Form1.cs line 4085) is a from-scratch implementation of Bithumb's authentication scheme. No official .NET SDK existed at the time of writing.

```csharp
private string Hash_HMAC(string sKey, string sData)
{
    byte[] rgbyKey = Encoding.UTF8.GetBytes(sKey);
    using (var hmacsha512 = new HMACSHA512(rgbyKey))
    {
        hmacsha512.ComputeHash(Encoding.UTF8.GetBytes(sData));
        return ByteToString(hmacsha512.Hash);  // hex
    }
}

// nonce = unix_seconds + milliseconds_padded(D03)
private long MicroSecTime() { ... }

// Bithumb-specific oddity: HMAC result is hex-encoded,
// then the hex string is Base64-encoded for the Api-Sign header
sAPI_Sign = Convert.ToBase64String(StringToByte(sResult));
```

Specific Bithumb quirks handled:
- **Null-byte separator** between endpoint, parameters, and nonce: `sEndPoint + (char)0 + sPostData + (char)0 + nNonce`
- **Hex-then-Base64 double encoding** of the HMAC output
- **Endpoint as part of the signed payload** rather than the URL only

The kind of work that only gets done when you reverse-engineer the protocol from a working example. Documented Bithumb specs in 2017–2018 left these details to the reader.

### 2. Linear regression for entry timing

```csharp
private double[] LINEAR_REGRESSION(double[] y_set) { ... }
```

A naive arbitrage bot fires on instantaneous spread. This one checks whether the spread is widening (entry) or narrowing (avoid — you'll arrive after it closes). Linear regression over the rolling window distinguishes the two.

This is the difference between "the spread is 0.7% right now" and "the spread was 0.4% five seconds ago and is opening" — only the second is actually tradable after blockchain confirmation delay.

### 3. Three data sources, three tools

```csharp
using WebSocketSharp;              // Upbit (real-time, native WebSocket)
using OpenQA.Selenium.Chrome;      // Bithumb fallback for what API doesn't expose
using Binance.Net;                 // Binance (mature SDK, no need to reinvent)
```

Pragmatic, not dogmatic. Each exchange gets the tool that fits its API maturity:
- **Upbit** had a clean WebSocket API → use it directly
- **Binance** had Binance.Net, well-maintained → no reason to reimplement
- **Bithumb** had a partial REST API and gaps that only the web UI revealed → Selenium fills the gaps

### 4. Operational awareness in code comments

```csharp
/*
 * 바이낸스 : REQUEST_WEIGHT=분당1,200회(초당20), ORDERS=초당10회, ORDERS=하루100,000회
 */
```

(Translation: "Binance: REQUEST_WEIGHT=1,200/min (20/sec), ORDERS=10/sec, 100,000/day")

That comment exists in production code because the author hit those limits. People who haven't operated trading systems don't write this comment.

### 5. State persistence

```csharp
private void FILEWRITE(string filename, string str) { ... }
private string[] FILEREAD(string filename) { ... }
```

Spread observations and simulation results write to disk. This is the substrate for offline backtesting — collect live data in sim mode, evaluate strategies later, then enable live execution selectively. The opposite of "fire-and-forget" bot design.

### 6. UI thread safety via delegates

```csharp
public delegate void NewGridData1Callback(string[,] data);
public delegate void SetTextCallback(string text);
```

WinForms requires UI updates from the UI thread. Multiple worker threads write to grids and text boxes via `Invoke`/`BeginInvoke` with these delegate types. The pattern that someone who has actually shipped a multithreaded WinForms tool develops.

---

## Code Structure (Functional View)

```
INIT
  ├─ BITHUMB_COIN_LISTUP / BINANCE_COIN_LISTUP / UPBIT_COIN_LISTUP
  ├─ BB_LISTUP / UB_LISTUP / UB_OVERLAP   → pair construction
  └─ FEE_CHK                              → fee table validation

Real-time data layer:
  ├─ BITHUMB_ORDERBOOK         (REST polling, via XCoinAPI for private endpoints)
  ├─ BINANCE_ORDERBOOK         (REST + Binance.Net)
  └─ UPBIT WebSocket           (WebSocketSharp)

Decision layer:
  ├─ SORT_PROCESS              → rank coins by spread per pair
  ├─ SELECT_PROCESS            → pick best opportunity
  ├─ LINEAR_REGRESSION         → momentum filter
  └─ FIND_HOGA                 → walk the order book for actual fillable size

Execution layer:
  ├─ BB_TRADE_PROCESS          → Bithumb–Binance leg
  ├─ UB_TRADE_PROCESS          → Upbit–Binance leg
  └─ TRADE_BUY / TRADE_SELL    → exchange-agnostic helpers

Auth and protocol:
  ├─ class XCoinAPI (line 4085) → Bithumb HMAC-SHA512 from scratch
  └─ UPBIT_API_REQ / UPBIT_REQUEST_DATA → Upbit protocol helpers
```

---

## Limitations and Caveats

- **Default to simulation**: `SIM = true` on startup. Live execution requires explicit gating. The cycle automation is less complete than `201901_PROJECT`'s 16-step state machine — this codebase optimizes for breadth-and-analysis, not for hands-off execution.
- **Single-file Form**: ~4,296 lines in `Form1.cs`. Same caveat as the sibling project.
- **Korean identifiers**: Function and variable names predominantly Korean.
- **No automated tests**: Validation was operational, not unit-tested.
- **Currency**: Bithumb signed its API differently after 2021; this XCoinAPI implementation is faithful to the 2018–2020 protocol and would need adjustment to match current spec.
- **Credentials**: All API keys and personal identifiers replaced with `{PLACEHOLDER}` tokens.

---

## What This Codebase Demonstrates

- **Protocol-level competence**: HMAC-SHA512 with exchange-specific encoding quirks implemented from scratch, not delegated to an SDK.
- **Quantitative thinking**: Linear regression over order-book history to filter entries, not blind spread-firing.
- **Tool-selection judgment**: WebSocket / REST / SDK / Selenium each used where it fit, not forced into a single pattern.
- **Operational empathy**: Rate limits annotated, state persistence built in, UI threading handled correctly.
- **Real exchange surface area**: Three exchanges, two pairs, four authentication schemes, all in one running tool.

For a CTO or senior trading-system engineer evaluating the author: the depth here is in the judgment calls, not in any individual function. Read the `XCoinAPI` class, then read how it gets called.
