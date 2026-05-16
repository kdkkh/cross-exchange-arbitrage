# Upbit–Binance Autonomous Arbitrage Engine (2019)

A C# WinForms trading system that runs an **autonomous 16-step arbitrage cycle** between Upbit (KRW market) and Binance (USDT market), bidirectionally. No human intervention required once running.

> Part of [Cross-Exchange Spot Arbitrage Systems](../README.en.md). See parent README for context on why this was built.

---

## What It Does

When margin between two exchanges is below 1%, a human clicking through "buy → withdraw → wait for deposit → sell" loses the margin to slippage and confirmation delay. This system removes the human from the loop entirely.

```
Cycle (executed independently in both directions):

  대기 (wait)        →  Watch order books, detect spread > threshold
  비트 (BTC base)    →  Convert position to BTC if needed
  구매 (buy)         →  Place buy order on source exchange
  전송 (transfer)    →  Withdraw coin on-chain to destination exchange
  입금 (deposit)     →  Poll for blockchain confirmation and exchange credit
  비투 (re-convert)  →  Convert back to target quote if needed
  판매 (sell)        →  Place sell order on destination
  종료 (close)       →  Reconcile balance, log result, return to wait state
```

Each stage is a separate function. Each direction (Upbit→Binance, Binance→Upbit) has its own copy of the 8 stages. The state machine drives itself; the GUI only displays what's happening.

---

## Design Choices Worth Noting

### 1. REST endpoints implemented directly, not through SDK abstractions

`UPBIT_REQUEST_전체입금주소확인`, `UPBIT_REQUEST_출금가능정보`, `UPBIT_REQUEST_입금대기확인`, and 12 more — 15 Upbit functions explicit. 13 Binance functions parallel. The Binance.Net SDK is used in places (order placement, balance), but the deposit/withdrawal/confirmation surface that matters for arbitrage cycle is direct HTTP.

Why: when something fails mid-cycle, you need to see the wire protocol. SDK abstractions hide the failure mode you actually need to debug.

### 2. JWT for Upbit, HMAC for Binance, side-by-side

```csharp
// UPBIT_PRIVATE_REQUEST (line 572)
// Upbit uses JWT with HS256 (System.IdentityModel.Tokens.Jwt)
JwtHeader header = new JwtHeader(...);
JwtPayload payload = ...;
var jwtToken = new JwtSecurityTokenHandler().WriteToken(secToken);

// Binance side uses Binance.Net (mature SDK, no point reinventing)
BINANCE_CLIENT.SetApiCredentials("{BINANCE_API_KEY}", "{BINANCE_API_SECRET}");
```

Different exchanges, different auth philosophies, both handled in the same form.

### 3. Two WebSocket connections, not one

```csharp
WebSocket UPBIT_CLIENT;       // KRW market
WebSocket UPBIT_CLIENT_BTC;   // BTC-quoted market
```

Upbit separates KRW-quoted pairs (KRW-BTC, KRW-ETH...) from BTC-quoted pairs (BTC-ETH, BTC-XRP...). Price discovery in these two markets behaves differently — Korean retail flow vs. crypto-native flow. Mixing them on one socket loses information about which market is leading. So they're separate connections, separate buffers, separate sort logic.

### 4. 4D order book state

```csharp
double[,,,] UPBIT_CHART_SET    = new double[2, 2, MEMORY_BUFF_SIZE, CHART_NUM];
// dimensions: [Market(KRW/BTC), Side(Ask/Bid), Coin, Time]

double[,,,] UPBIT_HOGA_SET     = new double[2, 4, MEMORY_BUFF_SIZE, HOGA_NUM];
// dimensions: [Market, AP/BP/AC/BC, Coin, OrderbookLevel]
```

The fourth dimension is time. Keeping a rolling window per (market × side × coin) lets the sort step compare not just the current spread but its trajectory.

### 5. No `SIM` flag

There's no simulation mode in this codebase. The system is designed to commit real trades when conditions match. Compare with `바이낸스_업비트_빗썸`, which defaults `SIM = true`.

---

## Code Structure (Functional View)

```
PROGRAM_INIT
   ├─ INIT()                           → bootstrap coin list, balances, addresses
   ├─ UPBIT_ORDERBOOK / _BTC           → WebSocket threads, 2 sockets
   ├─ BINANCE_ORDERBOOK                → REST polling thread
   ├─ DOLLAR_RATE                      → KRW/USD rate refresh
   └─ THREAD timer loop                → tick the state machine

Cycle stages (one set per direction):
   UPBIT_REAL_TRADE / BINANCE_REAL_TRADE  (entry)
   *_경로                                 (route optimization)
   *_BOU                                  (order register / buffer setup)
   *_TRADE_PROCESS                        (main dispatcher)
   *_TRADE_REGISTER                       (order recording)
   *_대기 → *_비트 → *_구매 → *_전송
       → *_입금 → *_비투 → *_판매 → *_종료

Support utilities:
   UPBIT_PRIVATE_REQUEST   → JWT signed request helper
   API_REQ                 → public GET helper
   SORT_STEP1 / SORT_STEP2 → spread ranking across coins
   수익률                  → expected profit calculation per route
```

---

## Limitations and Caveats

- **Single-file Form**: ~4,947 lines in `Form1.cs`. Justified for a solo-operated tool but not a pattern for team development.
- **Korean identifiers**: Most function names and inline comments are in Korean. Renaming is a finite task but not done in this snapshot.
- **No automated tests**: The system was validated by running it. There's no test harness.
- **Currency**: Bithumb's signature scheme changed in 2021, and several Upbit/Binance endpoints have changed shape. This snapshot is the 2019 production state; do not expect it to authenticate against 2026 endpoints unchanged.
- **Credentials**: All keys, secrets, wallet addresses, and personal email tickets are replaced with `{PLACEHOLDER}` tokens.

---

## What This Codebase Demonstrates

Not "I can write a Binance client." Anyone can. What this demonstrates:

- Familiarity with **multiple exchange APIs at protocol level**, not SDK level
- Understanding that **arbitrage at sub-1% margin requires full automation**, not faster clicking
- Ability to design **state machines that hold across blockchain confirmation windows** (BTC ~30min)
- Awareness of **market microstructure differences** (KRW vs BTC quote, retail vs crypto-native)
- Sustained operation of a real trading system, not a paper-trading exercise

If those signals matter for your hiring decision, the code is worth reading.
