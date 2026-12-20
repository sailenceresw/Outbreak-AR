// A tiny test runner: every public static void method named Test* in a class ending in "Tests"
// is run, and any exception fails it. Keeps CI free of NuGet and Unity.
using System;
using System.Linq;
using System.Reflection;

public static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!Equals(expected, actual)) throw new Exception(message + " (expected " + expected + ", got " + actual + ")");
    }
}

public static class TestRunner
{
    public static int Main()
    {
        var tests = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => t.Name.EndsWith("Tests"))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => m.Name.StartsWith("Test") && m.GetParameters().Length == 0)
            .OrderBy(m => m.DeclaringType.Name).ThenBy(m => m.Name)
            .ToList();

        int failed = 0;
        foreach (MethodInfo test in tests)
        {
            UnityEngine.PlayerPrefs.DeleteAll();
            string name = test.DeclaringType.Name + "." + test.Name;
            try
            {
                test.Invoke(null, null);
                Console.WriteLine("  pass  " + name);
            }
            catch (TargetInvocationException e)
            {
                failed++;
                Console.WriteLine("  FAIL  " + name + ": " + e.InnerException.Message);
            }
        }
        Console.WriteLine((tests.Count - failed) + " passed, " + failed + " failed");
        return failed == 0 && tests.Count > 0 ? 0 : 1;
    }
}
