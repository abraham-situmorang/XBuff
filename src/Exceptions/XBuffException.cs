namespace XBuff.Exceptions;

public class XBuffException : Exception
{
    public XBuffException(string message) : base(message) { }
    public XBuffException(string message, Exception innerException) : base(message, innerException) { }
}

public class InvalidMagicException : XBuffException
{
    public InvalidMagicException(string message = "Invalid XBuff magic header bytes. Expected 'XBUF'.") 
        : base(message) { }
}

public class UnsupportedVersionException : XBuffException
{
    public byte Version { get; }

    public UnsupportedVersionException(byte version) 
        : base($"Unsupported XBuff protocol version: {version}. Expected version 2.")
    {
        Version = version;
    }
}

public class KeyIndexOutOfBoundsException : XBuffException
{
    public ulong KeyIndex { get; }
    public int DictionarySize { get; }

    public KeyIndexOutOfBoundsException(ulong keyIndex, int dictionarySize) 
        : base($"Key index {keyIndex} is out of bounds for dictionary size {dictionarySize}.")
    {
        KeyIndex = keyIndex;
        DictionarySize = dictionarySize;
    }
}

public class MalformedDataException : XBuffException
{
    public MalformedDataException(string message) : base(message) { }
}

public class UnexpectedEndOfStreamException : XBuffException
{
    public UnexpectedEndOfStreamException(string message = "Unexpected end of XBuff byte stream encountered.") 
        : base(message) { }
}
