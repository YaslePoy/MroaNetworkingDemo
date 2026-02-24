using System;
using System.Runtime.InteropServices;
using mROA.Implementation;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.NetCode;

namespace MroaDots
{
    [BurstCompile]
    public struct MroaMessageRPC : IRpcCommand, IRpcCommandSerializer<MroaMessageRPC>
    {
        public byte MessageType;
        public RequestId RequestId;
        public unsafe byte* Data;
        public ushort DataSize;

        private bool _isInvalid;
        
        public MroaMessageRPC(NetworkMessage message)
        {
            unsafe
            {
                MessageType = (byte)message.MessageType;
                RequestId = message.Id;
                
                DataSize = (ushort)message.Data.Length;
                Data = (byte*)UnsafeUtility.MallocTracked(message.Data.Length, UnsafeUtility.AlignOf<byte>(),
                    Allocator.Persistent, 0);

                fixed (byte* original = message.Data)
                {
                    Buffer.MemoryCopy(original, Data, message.Data.Length, message.Data.Length);
                }
                _isInvalid = false;
            }
        }
        
        public void Serialize(ref DataStreamWriter writer, in RpcSerializerState state, in MroaMessageRPC data)
        {
            unsafe
            {
                writer.WriteULong(data.RequestId.P0);
                writer.WriteULong(data.RequestId.P1);
                writer.WriteUShort(DataSize);
                writer.WriteByte(MessageType);
                writer.WriteBytes(new Span<byte>(Data, DataSize));
            }
        }

        public  void Deserialize(ref DataStreamReader reader, in RpcDeserializerState state,
            ref MroaMessageRPC data)
        {
            unsafe
            {
                data.RequestId.P0 = reader.ReadULong();
                data.RequestId.P1 = reader.ReadULong();
                data.DataSize = reader.ReadUShort();
                data.MessageType = reader.ReadByte();
                data.Data = (byte*)UnsafeUtility.MallocTracked(data.DataSize, UnsafeUtility.AlignOf<byte>(),
                    Allocator.Persistent, 0);
                Span<byte> buffer = new Span<byte>(data.Data, data.DataSize);
                reader.ReadBytes(buffer);
            }
        }

        public PortableFunctionPointer<RpcExecutor.ExecuteDelegate> CompileExecute()
        {
            return InvokeExecuteFunctionPointer;
        }

        static readonly PortableFunctionPointer<RpcExecutor.ExecuteDelegate> InvokeExecuteFunctionPointer =
            new(InvokeExecute);

        [BurstCompile(DisableDirectCall = true)]
        private static void InvokeExecute(ref RpcExecutor.Parameters parameters)
        {
            RpcExecutor.ExecuteCreateRequestComponent<MroaMessageRPC, MroaMessageRPC>(ref parameters);
        }

        public readonly NetworkMessage ToNetworkMessage()
        {
            if (_isInvalid)
                throw new Exception("Use after free");
            unsafe
            {
                return new NetworkMessage()
                {
                    Id = RequestId,
                    MessageType = (EMessageType)MessageType,
                    Data = new Span<byte>(Data, DataSize).ToArray()
                };
            }
        }

        
        public void Free()
        {
            unsafe
            {
                UnsafeUtility.FreeTracked(Data, Allocator.Temp);
            }
            _isInvalid = true;
        }
    }
}