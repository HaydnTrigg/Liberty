using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Liberty.Platform;

namespace Liberty.DedicatedServer;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Platform.Host.Start(new HostOptions("LibertyServer", HostKind.Server));
        try
        {
            return Run(args);
        }
        finally
        {
            Platform.Host.Stop();
        }
    }

    private static int Run(string[] args)
    {
        ManualResetEventSlim exited = new();
        List<PosixSignalRegistration> registrations = [];
        foreach (PosixSignal signal in (PosixSignal[])[PosixSignal.SIGINT, PosixSignal.SIGQUIT, PosixSignal.SIGHUP, PosixSignal.SIGTERM])
        {
            registrations.Add(PosixSignalRegistration.Create(signal, context =>
            {
                context.Cancel = true;
                Server.DedicatedServer.Stop();
                if (context.Signal is PosixSignal.SIGHUP or PosixSignal.SIGTERM)
                {
                    exited.Wait();
                }
            }));
        }
        try
        {
            return Server.DedicatedServer.Run(args);
        }
        finally
        {
            exited.Set();
            foreach (PosixSignalRegistration registration in registrations)
            {
                registration.Dispose();
            }
        }
    }
}
