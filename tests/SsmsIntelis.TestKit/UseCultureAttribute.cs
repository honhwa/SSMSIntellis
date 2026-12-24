using System;
using System.Globalization;
using System.Reflection;
using System.Threading;
using Xunit.Sdk;

namespace SsmsIntelis.TestKit
{
    /// <summary>Runs a test under a specific culture (P-13).</summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
    public sealed class UseCultureAttribute : BeforeAfterTestAttribute
    {
        private readonly CultureInfo _culture;
        private readonly CultureInfo _uiCulture;
        private CultureInfo _originalCulture;
        private CultureInfo _originalUiCulture;

        /// <summary>Sets CurrentCulture and CurrentUICulture to <paramref name="culture"/>.</summary>
        public UseCultureAttribute(string culture) : this(culture, culture) { }

        /// <summary>Sets CurrentCulture and CurrentUICulture separately.</summary>
        public UseCultureAttribute(string culture, string uiCulture)
        {
            _culture = new CultureInfo(culture, false);
            _uiCulture = new CultureInfo(uiCulture, false);
        }

        /// <inheritdoc />
        public override void Before(MethodInfo methodUnderTest)
        {
            var thread = Thread.CurrentThread;
            _originalCulture = thread.CurrentCulture;
            _originalUiCulture = thread.CurrentUICulture;
            thread.CurrentCulture = _culture;
            thread.CurrentUICulture = _uiCulture;
        }

        /// <inheritdoc />
        public override void After(MethodInfo methodUnderTest)
        {
            var thread = Thread.CurrentThread;
            thread.CurrentCulture = _originalCulture;
            thread.CurrentUICulture = _originalUiCulture;
        }
    }
}
