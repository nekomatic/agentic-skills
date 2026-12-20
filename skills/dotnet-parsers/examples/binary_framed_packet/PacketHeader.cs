namespace Example.BinaryFraming;

internal readonly record struct PacketHeader(ushort Magic, ushort Version, ushort Kind, int BodyLength);
