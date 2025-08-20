# XBuff

XBuff is a new data format library for cross-platform data exchange. It is designed to overcome the limitations of JSON, XML, and Protobuf by providing:
- More compact representation with adaptive key compression.
- Still self-describing, human-readable without requiring schema.
- Supports both text & binary modes.
- Secure by design with per-field encryption.
- Streaming-friendly for large-scale data processing.
XBuff targets .NET Standard 2.0, making it usable across Windows, Linux, macOS, Android, iOS, and even Unity.

5 Key Advantages:
1. Compact & Fast → smaller payloads than JSON/XML, faster parsing.
2. Hybrid Mode → human-readable (text mode) and optimized (binary mode).
3. Schema-Optional → flexible, readable even without schema definition.
4. Field-Level Security → built-in encryption only for sensitive fields.
5. Backward Compatible → resilient to version differences between servers.



📊 XBuff Data Format Preview

🔹 Text Compressed (Human-Readable)

> #K[id,name,role];[12345,"Bommm","admin"]

* #K[...] → key map (compressed, listed once).

* [...] → values using the mapped keys.

* Human-readable, compact, and still self-describing.


🔹 Binary Encoded (Machine-Optimized)

> [01|12345][02|"Bommm"][03|"admin"]

* Keys replaced with short numeric tokens.
* More efficient for transfer and parsing.
* Ideal for cross-server and IoT communication

👉 Both formats are interchangeable and can be converted on the fly.
Text mode is easy to debug, while binary mode is optimized for performance.
