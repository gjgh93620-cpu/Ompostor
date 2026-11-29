using System;

namespace Ompostor.Patcher.Shared.Events
{
    public class ErrorEventArgs : EventArgs
    {
        public ErrorEventArgs(string message)
        {
            Message = message;
        }

        public string Message { get; }
    }
}
