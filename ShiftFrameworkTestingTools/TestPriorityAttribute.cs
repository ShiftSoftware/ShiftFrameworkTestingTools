using System.Reflection;
using Xunit.Sdk;
using Xunit.v3;

namespace ShiftSoftware.ShiftFrameworkTestingTools;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public class TestPriorityAttribute : Attribute
{
    public int Priority { get; private set; }

    public TestPriorityAttribute(int priority) => Priority = priority;
}
/// <summary>
/// Runs tests in the order of their <see cref="TestPriorityAttribute"/>, lowest first; tests with the same priority run
/// in name order. To order the test methods of a class, use it with <c>[TestMethodOrderer(typeof(PriorityOrderer))]</c>.
/// With <c>[TestCaseOrderer]</c>, xunit v3 orders only the cases inside one test method (the rows of a theory), so
/// the methods then run in the order reflection lists them, and that order changed with .NET 11.
/// </summary>
public class PriorityOrderer : ITestCaseOrderer, ITestMethodOrderer
{
    public IReadOnlyCollection<TTestMethod> OrderTestMethods<TTestMethod>(IReadOnlyCollection<TTestMethod> testMethods)
        where TTestMethod : notnull, ITestMethod =>
        testMethods
            .OrderBy(testMethod => testMethod is IXunitTestMethod xunitTestMethod
                ? xunitTestMethod.Method.GetCustomAttribute<TestPriorityAttribute>()?.Priority ?? 0
                : 0)
            .ThenBy(testMethod => testMethod.MethodName, StringComparer.Ordinal)
            .ToList();

    public IReadOnlyCollection<TTestCase> OrderTestCases<TTestCase>(IReadOnlyCollection<TTestCase> testCases)
        where TTestCase : notnull, ITestCase
    {
        var sortedMethods = new SortedDictionary<int, List<TTestCase>>();

        foreach (TTestCase testCase in testCases)
        {
            int priority = 0;

            // Get assembly, type and method info from the test case
            var testClassName = testCase.TestClassName;
            var testMethodName = testCase.TestMethodName;

            // Find the assembly containing the test
            var testAssembly = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetType(testClassName) != null);

            if (testAssembly != null)
            {
                var type = testAssembly.GetType(testClassName);
                if (type != null)
                {
                    var methodInfo = type.GetMethod(testMethodName);
                    if (methodInfo != null)
                    {
                        var priorityAttribute = methodInfo.GetCustomAttribute<TestPriorityAttribute>();
                        if (priorityAttribute != null)
                        {
                            priority = priorityAttribute.Priority;
                        }
                    }
                }
            }

            GetOrCreate(sortedMethods, priority).Add(testCase);
        }

        var orderedCases = sortedMethods.Keys
            .SelectMany(priority => sortedMethods[priority]
                .OrderBy(testCase => testCase.TestMethodName))
            .ToList();

        return orderedCases;
    }

    private static TValue GetOrCreate<TKey, TValue>(
        IDictionary<TKey, TValue> dictionary, TKey key)
        where TKey : struct
        where TValue : new() =>
        dictionary.TryGetValue(key, out TValue? result)
            ? result
            : (dictionary[key] = new TValue());
}
