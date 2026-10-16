# XBuff (eXtended Buffer) v2.0

[![.NET 10](https://img.shields.io/badge/.NET-10.0-purple.svg)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Status: Tests Passing](https://img.shields.io/badge/tests-29%2F29%20passed-brightgreen.svg)]()

**XBuff** is a next-generation, schema-free binary & text data interchange format designed as a high-density, high-throughput replacement for JSON in distributed systems, microservices, and databases.

---

## 🚀 Key Advantages

1. **Schema-Free & Self-Describing**: Native compatibility with arbitrary hierarchical JSON (objects, arrays, primitives) without requiring pre-compiled `.proto` files.
2. **Key Deduplication (Dictionary Interning Table)**: Field names are declared once in a document-level dictionary header, completely eliminating key repetition overhead.
3. **Tabular Vector Container (`0xD4`)**: Collections of uniform objects (database rows, REST lists) are automatically vectorized into tabular column streams, achieving near-Protobuf byte density.
4. **Dual Interchange Formats**:
   - **Wire Binary (`.xbf`)**: Ultra-compact byte stream with LEB128 varint tokens, 1-byte opcode tags, and optional Brotli compression.
   - **Diagnostic Text (`.xbft`)**: 100% human-readable representation for terminal debugging and config files.
5. **Universal Conformance Suite**: Backed by a formal specification ([RFC-001](spec/RFC-001-XBUFF-SPECIFICATION.md)) and an automated multi-language test suite.

---

## 📊 Comparison

| Feature | JSON | MessagePack | Protobuf v3 | XBuff v2 |
|---|---|---|---|---|
| **Human Readable Mode** | Yes | No | No (requires schema) | **Yes (`.xbft`)** |
| **Schema-Free / Dynamic** | Yes | Yes | No (requires `.proto`) | **Yes** |
| **Key Deduplication** | None (100% duplicate) | None (100% duplicate) | Stripped to field ID | **Yes (Dictionary Table)** |
| **Tabular Batch Density** | Poor | Poor | Good | **Peak (Tabular Container)** |
| **Zero IDL Compilation** | Yes | Yes | No | **Yes** |
| **Target Runtime** | Any | Any | Any | **.NET 10 (C#) / Cross-Language Spec** |

---

## 🛠️ Quickstart (.NET 10)

### 1. Serialize C# Model to XBuff Binary
```csharp
using XBuff.Serialization;

public record Customer(int Id, string Name, string Email, bool Active, double Balance);

var customer = new Customer(101, "Abraham Situmorang", "abraham@example.com", true, 1250000.50);

// Serialize to byte[] (binary wire format)
byte[] binaryBytes = XBuffSerializer.SerializeToBinary(customer);

// Deserialize back to strongly-typed model
Customer? restored = XBuffSerializer.DeserializeFromBinary<Customer>(binaryBytes);
```

### 2. Tabular Vectorization on Collections
When serializing an array or list of uniform objects, XBuff automatically compresses them into a `TabularArray`:
```csharp
var customers = GetCustomerList(); // List of 1,000 customers

// Automatically uses TabularArray container (0xD4)
byte[] payload = XBuffSerializer.SerializeToBinary(customers);

// Optionally enable Brotli compression
byte[] compressed = XBuffSerializer.SerializeToBinary(customers, new XBuffSerializerOptions 
{ 
    Compress = true 
});
```

### 3. Human-Readable Text Mode (`.xbft`)
```csharp
string textMode = XBuffSerializer.SerializeToText(customer);
Console.WriteLine(textMode);
```
Output:
```xbft
#K[Id,Name,Email,Active,Balance];
{
  #0: 101,
  #1: "Abraham Situmorang",
  #2: "abraham@example.com",
  #3: true,
  #4: 1250000.5
}
```

---

## 📁 Repository Structure

```
xbuff/
├── spec/
│   └── RFC-001-XBUFF-SPECIFICATION.md   # Formal RFC Wire Specification
├── src/
│   ├── Binary/                          # Binary Reader & Writer
│   ├── Buffers/                         # uLEB128 Varint & Pooled Buffer Writer
│   ├── Constants/                       # OpCodes, Tags & Headers
│   ├── Exceptions/                      # Custom RFC Exceptions
│   ├── Model/                           # DOM Tree (XBuffDocument & XBuffElement)
│   ├── Serialization/                   # Public High-Level API (XBuffSerializer)
│   ├── Text/                            # Text Format (.xbft) Formatter & Parser
│   └── XBuff.csproj                     # .NET 10 Class Library
└── tests/
    ├── conformance/                     # Universal Language-Agnostic JSON Test Cases
    │   ├── 01_primitives.json
    │   ├── 02_structures.json
    │   ├── 03_tabular.json
    │   └── 04_edge_cases.json
    └── XBuff.Tests/                     # xUnit Test Suite (29/29 Passing)
```

---

## 🧪 Running Tests

```bash
dotnet test
```

---

## 📄 License

MIT License. See [LICENSE](LICENSE) for details.
