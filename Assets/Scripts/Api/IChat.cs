using System;
using System.Threading.Tasks;
using mROA.Abstract;
using mROA.Implementation.Attributes;

namespace Api
{
    [SharedObjectInterface]
    public partial interface IChat : IShared
    {
        Task SendMessage(string name, string msg);
        event Action<string> OnMessageReceived;
    }

    [SharedObjectInterface]
    public interface IChatHub : IShared
    {
        Task<IChat> GetChat();
    }
}