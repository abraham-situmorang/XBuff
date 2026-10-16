namespace XBuff.Model;

public enum XBuffValueKind : byte
{
    Null = 0,
    Boolean = 1,
    Integer = 2,
    Float = 3,
    String = 4,
    Bytes = 5,
    Timestamp = 6,
    Uuid = 7,
    Array = 8,
    Object = 9,
    TabularArray = 10
}
