namespace XBuff.Core
{
    public class XBuffTokens
    {
        private readonly Dictionary<string, byte> _keyToToken = new();
        private readonly Dictionary<byte, string> _tokenToKey = new();
        private byte _nextToken = 1;

        public byte GetOrCreateToken(string key)
        {
            if (_keyToToken.TryGetValue(key, out var token))
                return token;

            if (_nextToken == byte.MaxValue)
                throw new InvalidOperationException("Token limit exceeded");

            token = _nextToken++;
            _keyToToken[key] = token;
            _tokenToKey[token] = key;
            return token;
        }

        public string GetKey(byte token) => _tokenToKey[token];
        public bool TryGetKey(byte token, out string? key) => _tokenToKey.TryGetValue(token, out key);

        public IReadOnlyDictionary<string, byte> GetKeyMapping() => _keyToToken;
        public IReadOnlyDictionary<byte, string> GetTokenMapping() => _tokenToKey;

        public void ImportMappings(IReadOnlyDictionary<string, byte> mappings)
        {
            foreach (var (key, token) in mappings)
            {
                _keyToToken[key] = token;
                _tokenToKey[token] = key;
            }
            _nextToken = (byte)(mappings.Values.Max() + 1);
        }
    }
}