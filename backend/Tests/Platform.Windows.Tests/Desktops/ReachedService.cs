using System.Reflection;

namespace Platform.Windows.Tests.Desktops
{
    /// <summary>Hands each call on to a service, from a thread on the hidden desktop.</summary>
    public class ReachedService : DispatchProxy
    {
        public HiddenDesktop Desktop { get; set; } = null!;
        public object Service { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return Desktop.Ask(() => targetMethod!.Invoke(Service, BindingFlags.DoNotWrapExceptions, null, args, null));
        }
    }
}
