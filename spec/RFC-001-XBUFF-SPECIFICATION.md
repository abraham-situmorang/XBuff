# RFC-001: XBuff Data Interchange Format Specification (Version 2.0)

- **Status**: Draft / Proposed Standard
- **Author**: Abraham Situmorang
- **Date**: October 2026
- **Category**: Data Serialization, Wire Protocol, Cross-Language Interchange
- **MIME Types**: 
  - Binary Mode: `application/x-xbuff`
  - Text Mode: `application/x-xbuff-text`
- **File Extensions**: `.xbf` (Binary), `.xbft` (Text)

---

## 1. Abstract & Motivation

JSON (JavaScript Object Notation) is the ubiquitous standard for web APIs, distributed microservices, and database serialization. However, JSON suffers from significant overhead in high-throughput and bandwidth-constrained systems:
1. **Redundant Key Repetition**: In collections of objects (e.g., database query results, REST collections, message queues), every record redundantly repeats its field names (e.g., `"customer_id"`, `"transaction_timestamp"`), routinely accounting for 40%–70% of network payloads.
2. **Parsing Cost & Memory Allocations**: Text-based parsers require CPU-heavy character-by-character scanning, UTF-8 validation, number-to-string conversions, and high memory allocations.
3. **Lack of Native Binary & Compact Types**: Binary data requires Base64 inflation (+33% size), and timestamps lack precise standard byte encodings.

While **Protocol Buffers (Protobuf)**, **FlatBuffers**, and **Avro** solve payload density, they mandate strict, pre-compiled Interface Definition Language (IDL) schema files (`.proto`), making them rigid and unsuited for dynamic schemas, schema-less document stores, or arbitrary JSON payloads.

**XBuff (eXtended Buffer)** provides a hybrid, self-describing, schema-free data interchange standard that:
- Natively represents **arbitrary JSON hierarchical tree structures** (objects, arrays, primitives).
- Eliminates key duplication via **Document-Level String Interning (Dictionary Table)**.
- Unlocks near-Protobuf byte density for tabular object arrays via **Tabular Vector Containers**.
- Provides both an ultra-compact **Binary Wire Format (`.xbf`)** and a human-readable **Text Diagnostic Format (`.xbft`)**.
- Is completely independent of any programming language, operating system, or framework runtime.

---

## 2. Terminology & Conventions

The key words "MUST", "MUST NOT", "REQUIRED", "SHALL", "SHALL NOT", "SHOULD", "SHOULD NOT", "RECOMMENDED", "NOT RECOMMENDED", "MAY", and "OPTIONAL" in this document are to be interpreted as described in BCP 14 [RFC 2119] [RFC 8174].

- **Document**: A complete, self-contained unit of XBuff serialized data.
- **Key Table / Dictionary**: An ordered sequence of unique UTF-8 field names declared at the beginning of a document.
- **Key ID**: A zero-based unsigned integer identifying an entry in the Key Table.
- **Varint (uLEB128)**: Unsigned Little-Endian Base 128 variable-length integer encoding.
- **Tag / OpCode**: A 1-byte prefix indicating the data type and/or inline payload length.

---

## 3. Data Model

XBuff represents an abstract type hierarchy identical in expressive power to JSON, with native extensions for binary blobs, exact timestamps, and tabular batching:

```
Value
 ├── Null
 ├── Boolean (True, False)
 ├── Integer (Signed 64-bit: -9,223,372,036,854,775,808 .. 9,223,372,036,854,775,807)
 ├── Float (IEEE 754 Single 32-bit & Double 64-bit Precision)
 ├── String (Unicode UTF-8)
 ├── Binary Blob (Raw byte sequence)
 ├── Timestamp (64-bit Signed Microseconds since Unix Epoch UTC)
 ├── Array (Ordered sequence of heterogeneous Values)
 ├── Map (Unordered collection of Key-Value pairs, where Key is a String)
 └── TabularArray (Optimized homogeneous array of uniform Maps sharing identical keys)
```

---

## 4. Binary Wire Format Specification (`.xbf`)

An XBuff binary stream consists of three contiguous segments:
1. **Header Frame**
2. **Dictionary Block (String Interning Table)**
3. **Payload Root Value**

```
+-------------------------------------------------------------------------+
|                              HEADER FRAME                               |
|  Magic Bytes [4B]  |  Version [1B]  |  Header Flags [1B]  |  Reserved   |
+-------------------------------------------------------------------------+
|                            DICTIONARY BLOCK                             |
|  Key Count [uLEB128] | [StrLen: uLEB128 + UTF8 String Bytes] * Count    |
+-------------------------------------------------------------------------+
|                           PAYLOAD ROOT VALUE                            |
|  Type Tag [1B] + Value Payload Data (Tree of Values / Tabular Array)    |
+-------------------------------------------------------------------------+
```

### 4.1. Header Frame (6 Bytes)

| Offset | Field | Type | Description |
|---|---|---|---|
| `0x00 - 0x03` | **Magic Bytes** | `uint8[4]` | MUST be ASCII `"XBUF"` (`0x58, 0x42, 0x55, 0x46`). Used for file identification and stream framing. |
| `0x04` | **Version** | `uint8` | MUST be `0x02` for this specification. |
| `0x05` | **Header Flags** | `uint8` | Bitmask defining document properties (see table below). |

#### Header Flags Bitmask:
* `Bit 0 (0x01)`: **Compression Flag**. When set, the entirety of the payload starting from the Dictionary Block to the end of the stream is compressed using standard Brotli (RFC 7932).
* `Bit 1 (0x02)`: **Streaming / Chunked Mode**. Reserved for multi-chunk streams.
* `Bits 2-7`: Reserved for future RFC revisions. MUST be initialized to `0`.

---

### 4.2. Variable-Length Integer Encoding (uLEB128)

All lengths, counts, and Key IDs MUST be encoded using Unsigned LEB128 (Variable-length Quantity).
- Each byte contains 7 bits of value data (least significant bits first).
- The highest bit (MSB, `0x80`) is set if more bytes follow.
- A single byte can represent values `0` through `127` (`0x00` - `0x7F`).
- Two bytes can represent values `0` through `16,383`.
- Parsers MUST NOT accept more than 10 bytes for a single uLEB128 (to prevent 64-bit integer overflow).

---

### 4.3. Dictionary Block

The Dictionary Block defines all string keys used across any Map or TabularArray within the document.
1. `dict_count`: `uLEB128`. Total number of keys in the dictionary.
2. For each key `i` from `0` to `dict_count - 1`:
   - `str_len`: `uLEB128` (Byte length of UTF-8 encoded key string).
   - `utf8_bytes`: Raw UTF-8 bytes (`str_len` bytes).

> **Rule**: Dictionary Key IDs are zero-indexed (`0, 1, 2, ... dict_count - 1`) based on their order of declaration in this block.

---

### 4.4. Value Encoding & Tag Reference (OpCode Map)

Every value begins with a 1-byte **Tag / OpCode**:

| Hex Range / Byte | Tag Name | Semantics | Payload Following Tag |
|---|---|---|---|
| `0x00 - 0x7F` | **FixInt** | Inline positive integer `0` .. `127` | None (value is embedded in the tag itself). |
| `0x80 - 0x8F` | **FixStr** | Inline UTF-8 string with length `0` .. `15` | `(tag & 0x0F)` raw UTF-8 bytes. |
| `0x90 - 0x9F` | **FixArray** | Array with item count `0` .. `15` | Followed by `N` recursively encoded values. |
| `0xA0 - 0xAF` | **FixMap** | Map with field count `0` .. `15` | Followed by `N` pairs of `[KeyID: uLEB128][Value]`. |
| `0xC0` | **Null** | Represents `null` / empty value | None. |
| `0xC2` | **False** | Boolean `false` | None. |
| `0xC3` | **True** | Boolean `true` | None. |
| `0xC4` | **Bin8** | Binary blob (length < 256) | `uint8 length` + `length` bytes. |
| `0xC5` | **Bin16** | Binary blob (length < 65,536) | `uint16 length (LE)` + `length` bytes. |
| `0xC6` | **Bin32** | Binary blob (length >= 65,536) | `uint32 length (LE)` + `length` bytes. |
| `0xCA` | **Float32** | IEEE 754 single precision (32-bit) | 4 bytes (Little-Endian). |
| `0xCB` | **Float64** | IEEE 754 double precision (64-bit) | 8 bytes (Little-Endian). |
| `0xCC` | **UInt8** | Unsigned 8-bit integer | 1 byte (`0` .. `255`). |
| `0xCD` | **UInt16** | Unsigned 16-bit integer | 2 bytes (Little-Endian). |
| `0xCE` | **UInt32** | Unsigned 32-bit integer | 4 bytes (Little-Endian). |
| `0xCF` | **UInt64** | Unsigned 64-bit integer | 8 bytes (Little-Endian). |
| `0xD0` | **Int8** | Signed 8-bit integer | 1 byte (`-128` .. `127`). |
| `0xD1` | **Int16** | Signed 16-bit integer | 2 bytes (Little-Endian). |
| `0xD2` | **Int32** | Signed 32-bit integer | 4 bytes (Little-Endian). |
| `0xD3` | **Int64** | Signed 64-bit integer | 8 bytes (Little-Endian). |
| `0xD4` | **TabularArray** | Vectorized uniform array of maps | Detailed in Section 4.5. |
| `0xD6` | **Timestamp** | Microseconds since Unix Epoch | 8 bytes signed `int64 (LE)`. |
| `0xD7` | **UUID** | RFC 4122 128-bit Universally Unique ID | 16 raw bytes. |
| `0xD9` | **Str8** | String length < 256 | `uint8 length` + UTF-8 bytes. |
| `0xDA` | **Str16** | String length < 65,536 | `uint16 length (LE)` + UTF-8 bytes. |
| `0xDB` | **Str32** | String length >= 65,536 | `uint32 length (LE)` + UTF-8 bytes. |
| `0xDC` | **Array16** | Array count < 65,536 | `uint16 count (LE)` + `N` values. |
| `0xDD` | **Array32** | Array count >= 65,536 | `uint32 count (LE)` + `N` values. |
| `0xDE` | **Map16** | Map count < 65,536 | `uint16 count (LE)` + `N` pairs of `[KeyID][Value]`. |
| `0xDF` | **Map32** | Map count >= 65,536 | `uint32 count (LE)` + `N` pairs of `[KeyID][Value]`. |
| `0xE0 - 0xFF` | **Negative FixInt** | Inline negative integer `-32` .. `-1` | None (value is `(int8)tag`). |

*All multi-byte numeric primitives MUST be serialized in Little-Endian byte order.*

---

### 4.5. TabularArray Container (`0xD4`)

The TabularArray is designed specifically for collections of uniform objects (e.g., SQL tables, REST lists). Instead of storing KeyIDs per row, the schema columns are listed once:

```
[Tag: 0xD4]
[Column Count: uLEB128]
[KeyID 0: uLEB128] [KeyID 1: uLEB128] ... [KeyID (ColumnCount - 1): uLEB128]
[Row Count: uLEB128]
[Row 0: Value 0] [Row 0: Value 1] ... [Row 0: Value (ColumnCount - 1)]
[Row 1: Value 0] ...
...
[Row (RowCount - 1): Value (ColumnCount - 1)]
```

When decoded into standard JSON or language objects, a `TabularArray` yields an array of maps identical to:
`[ { "col0": val0, "col1": val1 }, ... ]`.

---

## 5. Text Format Specification (`.xbft`)

The Text Format provides a 100% human-readable representation suitable for configuration files, debugging, and terminal logging.

### 5.1. Grammar (Extended Backus-Naur Form)

```ebnf
Document      ::= [ DictionaryDecl ] Value
DictionaryDecl::= "#K[" StringList "];" NewLine?
StringList    ::= Identifier ( "," Identifier )*
Identifier    ::= [a-zA-Z_][a-zA-Z0-9_]*

Value         ::= Null | Boolean | Number | String | Timestamp | Array | Map | TabularArray

Null          ::= "null"
Boolean       ::= "true" | "false"
Number        ::= "-"? [0-9]+ ( "." [0-9]+ )? ( [eE] [+-]? [0-9]+ )?
String        ::= '"' ( [^"\] | EscapeSequence )* '"'
EscapeSequence::= '\' ( ["\\/bfnrt] | 'u' HexDigit HexDigit HexDigit HexDigit )
Timestamp     ::= '@' ISO8601String

Array         ::= "[" [ Value ( "," Value )* ] "]"
Map           ::= "{" [ KeyValuePair ( "," KeyValuePair )* ] "}"
KeyValuePair  ::= ( KeyRef | String ) ":" Value
KeyRef        ::= "#" Integer

TabularArray  ::= "#T[" KeyRefList "]#" "[" [ Row ( ";" Row )* ] "]"
KeyRefList    ::= KeyRef ( "," KeyRef )*
Row           ::= Value ( "," Value )*
```

### 5.2. Text Mode Example

#### Standard Document Mode:
```xbft
#K[id,name,email,isActive,roles];
{
  #0: 101,
  #1: "Abraham Situmorang",
  #2: "abraham@example.com",
  #3: true,
  #4: ["admin", "developer"]
}
```

#### Uniform Tabular Mode:
```xbft
#K[id,name,score];
#T[#0,#1,#2]#[
  1, "Alice", 98.5;
  2, "Bob", 84.0;
  3, "Charlie", 91.2
]
```

---

## 6. Implementation & Conformance Rules

Any conforming XBuff serializer or deserializer MUST satisfy the following invariants:

1. **Roundtrip Invariance**: Deserializing a valid XBuff binary and re-serializing it MUST produce a semantically identical data model.
2. **UTF-8 Correctness**: Key strings and value strings MUST be valid UTF-8. Ill-formed byte sequences MUST be rejected with a `MalformedDataException`.
3. **Dictionary Index Bounds**: Any `KeyID` referencing an index greater than or equal to `dict_count` MUST trigger an immediate deserialization error.
4. **Nesting Depth Protection**: Parsers MUST enforce a configurable recursion depth limit (default: 64 levels) to mitigate stack overflow attacks (DoS).
5. **Memory Allocation Safety**: Parsers reading length fields (e.g., `uint32 length` for strings or arrays) MUST NOT pre-allocate unverified memory buffers prior to reading bytes from the underlying stream.

---

## 7. Comparative Analysis

| Feature | Standard JSON | MessagePack | Protocol Buffers v3 | XBuff v2 |
|---|---|---|---|---|
| **Human Readable Mode** | Yes | No (Binary only) | No (TextProto needs schema) | **Yes (`.xbft`)** |
| **Self-Describing (Schema-free)**| Yes | Yes | No (Requires `.proto`) | **Yes** |
| **Key Deduplication** | None (100% duplicate) | None (100% duplicate) | Perfect (Stripped to field tag) | **High (Dictionary Table)** |
| **Tabular Batch Density** | Poor | Poor | Good | **Peak (Tabular Container)** |
| **Raw Binary Blobs** | No (Base64 +33%) | Yes | Yes | **Yes** |
| **Native Timestamps** | No (Strings) | Extension type | Int64 nanos | **Yes (Microsecond int64)** |
| **Zero-IDL Setup** | Yes | Yes | No | **Yes** |
