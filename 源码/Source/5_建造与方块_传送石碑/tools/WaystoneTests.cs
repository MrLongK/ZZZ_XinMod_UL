// WaystoneTests.cs -- offline unit tests for WaystoneCore.cs.
//
// WaystoneCore has no Unity / Assembly-CSharp dependency, so this compiles and
// runs on the desktop .NET Framework. build.ps1 runs it on every build.
//
// Exit code 0 = all tests passed, 1 = at least one failure (build is aborted).

using System;
using System.Collections.Generic;
using System.Text;
using System.Xml;
using ULWaystone;

internal static class WaystoneTests
{
    private static int passed;
    private static int failed;
    private static string group = "";

    private static void Section(string _name)
    {
        group = _name;
        Console.WriteLine();
        Console.WriteLine("== " + _name);
    }

    private static void Check(bool _cond, string _name)
    {
        if (_cond)
        {
            passed++;
        }
        else
        {
            failed++;
            Console.WriteLine("  FAIL [" + group + "] " + _name);
        }
    }

    private static void Eq(int _expected, int _actual, string _name)
    {
        if (_expected == _actual)
        {
            passed++;
        }
        else
        {
            failed++;
            Console.WriteLine("  FAIL [" + group + "] " + _name
                + " -- expected <" + _expected + "> got <" + _actual + ">");
        }
    }

    private static void Eq(string _expected, string _actual, string _name)
    {
        if (string.Equals(_expected, _actual, StringComparison.Ordinal))
        {
            passed++;
        }
        else
        {
            failed++;
            Console.WriteLine("  FAIL [" + group + "] " + _name
                + " -- expected <" + _expected + "> got <" + _actual + ">");
        }
    }

    private static int Main()
    {
        TestNormalizeName();
        TestDistance();
        TestEscape();
        TestRoundTrip();
        TestMalformedXml();
        TestListOperations();
        TestUniqueNames();
        TestCap();
        TestRecallRange();
        TestPaging();

        Console.WriteLine();
        Console.WriteLine("passed: " + passed + "   failed: " + failed);
        if (failed == 0)
        {
            Console.WriteLine("ALL TESTS PASSED");
            return 0;
        }
        Console.WriteLine("TESTS FAILED");
        return 1;
    }

    // name

    private static void TestNormalizeName()
    {
        Section("NormalizeName");

        Eq(WaystoneCore.DefaultName, WaystoneCore.NormalizeName(null), "null -> default");
        Eq(WaystoneCore.DefaultName, WaystoneCore.NormalizeName(""), "empty -> default");
        Eq(WaystoneCore.DefaultName, WaystoneCore.NormalizeName("   "), "spaces -> default");
        Eq(WaystoneCore.DefaultName, WaystoneCore.NormalizeName("\t\r\n"), "whitespace only -> default");

        Eq("North Base", WaystoneCore.NormalizeName("North Base"), "plain");
        Eq("North Base", WaystoneCore.NormalizeName("   North Base   "), "trimmed");
        Eq("North Base", WaystoneCore.NormalizeName("North    Base"), "inner runs collapsed");
        Eq("A B C", WaystoneCore.NormalizeName("A\tB\nC"), "tabs/newlines become single spaces");

        // XML-hostile characters are dropped so the store file stays well formed
        Eq("ab", WaystoneCore.NormalizeName("a<b>"), "angle brackets dropped");
        Eq("ab", WaystoneCore.NormalizeName("a&b"), "ampersand dropped");
        Eq("ab", WaystoneCore.NormalizeName("a\"b"), "quote dropped");
        Eq("ab", WaystoneCore.NormalizeName("a'b"), "apostrophe dropped");

        // control characters vanish
        string withControls = "a" + (char)7 + "b" + (char)27 + "c";
        Eq("abc", WaystoneCore.NormalizeName(withControls), "control chars dropped");

        // a name that is only hostile characters falls back to the default
        Eq(WaystoneCore.DefaultName, WaystoneCore.NormalizeName("&&&"), "all-hostile -> default");

        // CJK survives untouched
        Eq("\u5317\u90e8\u57fa\u5730", WaystoneCore.NormalizeName("\u5317\u90e8\u57fa\u5730"), "CJK kept");

        // length clamp
        string long30 = new string('x', WaystoneCore.MaxNameLength);
        string long60 = new string('x', WaystoneCore.MaxNameLength * 2);
        Eq(WaystoneCore.MaxNameLength, WaystoneCore.NormalizeName(long30).Length, "exactly max kept");
        Eq(WaystoneCore.MaxNameLength, WaystoneCore.NormalizeName(long60).Length, "over max clamped");
    }

    // distance

    // recall distance

    /// <summary>
    /// v3.4.0: the recall charm did nothing when the player was far from every
    /// waystone, because a block in an unloaded chunk reads back as air and the
    /// survival check therefore called every distant stone "torn down". The fix
    /// skips that check for stones that are too far away to judge, and this is
    /// the pure function that draws the line. These cases pin the line down.
    /// </summary>
    private static void TestRecallRange()
    {
        Section("Recall range");

        const float r = 48f;

        Check(WaystoneCore.IsNear(0, 0, 0f, 0f, r), "standing on the stone");
        Check(WaystoneCore.IsNear(47, 0, 0f, 0f, r), "47 blocks: still judged");
        Check(WaystoneCore.IsNear(48, 0, 0f, 0f, r), "48 blocks: edge is inclusive");
        Check(!WaystoneCore.IsNear(49, 0, 0f, 0f, r), "49 blocks: handed to the registry");
        Check(!WaystoneCore.IsNear(5000, -3000, 0f, 0f, r), "thousands of blocks away");

        // diagonal must use the real distance, not the larger single axis
        Check(!WaystoneCore.IsNear(34, 34, 0f, 0f, r), "diagonal 48.08 blocks: out");
        Check(WaystoneCore.IsNear(33, 33, 0f, 0f, r), "diagonal 46.67 blocks: in");

        Check(WaystoneCore.IsNear(-48, 0, 0f, 0f, r), "negative coords behave the same");

        // the coordinates straight out of the player's log
        Check(WaystoneCore.IsNear(-1852, 1047, -1852.5f, 1046.5f, r), "live coords: at the stone");
        Check(!WaystoneCore.IsNear(-1852, 1047, -1901f, 1047f, r), "live coords: 49 blocks away");
    }

    private static void TestDistance()
    {
        Section("Distance");

        Eq(0, WaystoneCore.Distance(10, 5, 10, 10, 99, 10), "same column ignores Y");
        Eq(3, WaystoneCore.Distance(0, 0, 0, 3, 0, 0), "pure X");
        Eq(4, WaystoneCore.Distance(0, 0, 0, 0, 0, 4), "pure Z");
        Eq(5, WaystoneCore.Distance(0, 0, 0, 3, 0, 4), "3-4-5 triangle");
        Eq(5, WaystoneCore.Distance(-3, 0, -4, 0, 0, 0), "negative quadrants");
        Eq(3, WaystoneCore.Distance(0, 0, 0, 2, 0, 2), "rounds to nearest");
    }

    // escape

    private static void TestEscape()
    {
        Section("EscapeAttr");

        Eq("", WaystoneCore.EscapeAttr(null), "null -> empty");
        Eq("", WaystoneCore.EscapeAttr(""), "empty -> empty");
        Eq("plain", WaystoneCore.EscapeAttr("plain"), "plain untouched");
        Eq("a&amp;b", WaystoneCore.EscapeAttr("a&b"), "ampersand");
        Eq("a&lt;b&gt;", WaystoneCore.EscapeAttr("a<b>"), "angles");
        Eq("a&quot;b", WaystoneCore.EscapeAttr("a\"b"), "double quote");
        Eq("a&apos;b", WaystoneCore.EscapeAttr("a'b"), "apostrophe");
    }

    // roundtrip

    private static void TestRoundTrip()
    {
        Section("Serialize / Deserialize");

        List<WaystoneEntry> src = new List<WaystoneEntry>();
        src.Add(new WaystoneEntry("North Base", 100, 40, -200));
        src.Add(new WaystoneEntry("\u5357\u90e8\u77ff\u533a", -33, 12, 4567));
        src.Add(new WaystoneEntry("Trader & Friends <A>", 1, 2, 3));

        string xml = WaystoneCore.Serialize(src);

        Check(xml.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>"), "has xml declaration");
        Check(xml.Contains("<waystones version=\"1\">"), "has root");
        Check(xml.Contains("</waystones>"), "closes root");

        // the emitted document must itself be valid XML
        bool parsed = true;
        try
        {
            XmlDocument d = new XmlDocument();
            d.LoadXml(xml);
        }
        catch (Exception)
        {
            parsed = false;
        }
        Check(parsed, "emitted document is well formed XML");

        List<WaystoneEntry> back = WaystoneCore.Deserialize(xml);
        Eq(3, back.Count, "count survived");
        Eq("North Base", back[0].Name, "name 0");
        Eq(100, back[0].X, "x 0");
        Eq(40, back[0].Y, "y 0");
        Eq(-200, back[0].Z, "z 0");
        Eq("\u5357\u90e8\u77ff\u533a", back[1].Name, "CJK name survived");
        Eq(-33, back[1].X, "x 1");
        Eq(4567, back[1].Z, "z 1");
        // hostile characters are stripped on the way back in, not corrupted;
        // the spaces they leave behind collapse into one
        Eq("Trader Friends A", back[2].Name, "hostile chars stripped on read");

        // v3.1.0: the home flag survives the round trip, and an entry that never
        // had it reads back as false -- which is exactly what an old save file
        // written by 3.0.0 or earlier must do, or every stone would claim to be
        // home on the first load after the update.
        List<WaystoneEntry> hs = new List<WaystoneEntry>();
        hs.Add(new WaystoneEntry("Old Stone", 5, 6, 7));
        hs.Add(new WaystoneEntry("Home Stone", 8, 9, 10));
        hs[1].Home = true;

        string hx = WaystoneCore.Serialize(hs);
        Check(hx.Contains("home=\"1\""), "home flag written to disk");

        List<WaystoneEntry> hb = WaystoneCore.Deserialize(hx);
        Eq(2, hb.Count, "home round trip count");
        Check(!hb[0].Home, "entry without the flag stays false");
        Check(hb[1].Home, "home entry survives the round trip");
        Check(hs[1].Clone().Home, "clone carries the home flag");

        // a 3.0.0 document has no home attribute at all
        List<WaystoneEntry> legacy = WaystoneCore.Deserialize(
            "<?xml version=\"1.0\"?><waystones version=\"1\"><waystone name=\"a\" x=\"1\" y=\"2\" z=\"3\" /></waystones>");
        Eq(1, legacy.Count, "legacy document still parses");
        Check(!legacy[0].Home, "legacy document has no home set");

        // empty list round trip
        Eq(0, WaystoneCore.Deserialize(WaystoneCore.Serialize(new List<WaystoneEntry>())).Count, "empty list");
        Eq(0, WaystoneCore.Deserialize(null).Count, "null xml");
        Eq(0, WaystoneCore.Deserialize("").Count, "empty xml");
    }

    // bad input

    private static void TestMalformedXml()
    {
        Section("Malformed input");

        // missing attributes -> entry skipped, no exception
        string missing = "<?xml version=\"1.0\"?><waystones><waystone name=\"a\" x=\"1\" />"
                       + "<waystone name=\"b\" x=\"2\" y=\"3\" z=\"4\" /></waystones>";
        List<WaystoneEntry> a = WaystoneCore.Deserialize(missing);
        Eq(1, a.Count, "incomplete entry skipped");
        Eq("b", a[0].Name, "valid entry kept");

        // non-numeric coordinates -> skipped
        string bad = "<?xml version=\"1.0\"?><waystones><waystone name=\"a\" x=\"zz\" y=\"3\" z=\"4\" />"
                   + "<waystone name=\"b\" x=\"7\" y=\"8\" z=\"9\" /></waystones>";
        List<WaystoneEntry> b = WaystoneCore.Deserialize(bad);
        Eq(1, b.Count, "non-numeric skipped");
        Eq("b", b[0].Name, "second kept");

        // no name attribute -> default name
        string noName = "<?xml version=\"1.0\"?><waystones><waystone x=\"5\" y=\"6\" z=\"7\" /></waystones>";
        List<WaystoneEntry> c = WaystoneCore.Deserialize(noName);
        Eq(1, c.Count, "nameless entry accepted");
        Eq(WaystoneCore.DefaultName, c[0].Name, "nameless -> default");

        // wrong root: nothing found, no exception
        Eq(0, WaystoneCore.Deserialize("<?xml version=\"1.0\"?><other />").Count, "wrong root");

        // genuinely broken XML throws (WaystoneStore catches this and starts empty)
        bool threw = false;
        try
        {
            WaystoneCore.Deserialize("<waystones><waystone");
        }
        catch (Exception)
        {
            threw = true;
        }
        Check(threw, "broken XML throws (caller catches)");
    }

    // list handling

    private static void TestListOperations()
    {
        Section("Index / Set / Remove");

        List<WaystoneEntry> l = new List<WaystoneEntry>();
        Eq(-1, WaystoneCore.IndexOf(l, 1, 2, 3), "index in empty list");

        WaystoneCore.Set(l, 10, 20, 30, "Alpha");
        Eq(1, l.Count, "first add");
        Eq("Alpha", l[0].Name, "first name");
        Eq(0, WaystoneCore.IndexOf(l, 10, 20, 30), "found after add");
        Eq(-1, WaystoneCore.IndexOf(l, 10, 20, 31), "position must match exactly");

        WaystoneCore.Set(l, 10, 20, 30, "Alpha Renamed");
        Eq(1, l.Count, "re-add same position does not duplicate");
        Eq("Alpha Renamed", l[0].Name, "re-add renames in place");

        WaystoneCore.Set(l, 40, 50, 60, "Beta");
        Eq(2, l.Count, "second position added");
        Eq("Alpha Renamed", l[0].Name, "order stable");
        Eq("Beta", l[1].Name, "order stable 2");

        Check(WaystoneCore.Remove(l, 10, 20, 30), "remove existing");
        Eq(1, l.Count, "removed");
        Eq("Beta", l[0].Name, "survivor");
        Check(!WaystoneCore.Remove(l, 999, 999, 999), "remove missing returns false");
        Eq(1, l.Count, "missing remove is a no-op");
    }

    // unique names

    private static void TestUniqueNames()
    {
        Section("Unique names");

        List<WaystoneEntry> l = new List<WaystoneEntry>();
        WaystoneCore.Set(l, 1, 1, 1, "Base");
        Eq("Base", l[0].Name, "first keeps name");

        WaystoneCore.Set(l, 2, 2, 2, "Base");
        Eq("Base (2)", l[1].Name, "second gets suffix");

        WaystoneCore.Set(l, 3, 3, 3, "Base");
        Eq("Base (3)", l[2].Name, "third gets suffix");

        WaystoneCore.Set(l, 4, 4, 4, "Other");
        Eq("Other", l[3].Name, "distinct name untouched");

        // case-insensitive clash is still a clash; (2) and (3) are already taken
        // by the earlier "Base" entries, so the next free suffix is (4)
        WaystoneCore.Set(l, 5, 5, 5, "base");
        Eq("base (4)", l[4].Name, "case-insensitive clash suffixed");

        // re-registering the same position with the same name does not self-suffix
        WaystoneCore.Set(l, 1, 1, 1, "Base");
        Eq("Base", l[0].Name, "rename to own name is stable");
    }

    // cap

    private static void TestCap()
    {
        Section("Entry cap");

        List<WaystoneEntry> l = new List<WaystoneEntry>();
        for (int i = 0; i < WaystoneCore.MaxEntries + 20; i++)
        {
            WaystoneCore.Set(l, i * 10, 64, 0, "W" + i.ToString());
        }
        Eq(WaystoneCore.MaxEntries, l.Count, "list capped at MaxEntries");

        // an entry inside the cap can still be renamed after the cap is hit
        WaystoneCore.Set(l, 0, 64, 0, "Renamed");
        Eq("Renamed", l[0].Name, "rename works at cap");
        Eq(WaystoneCore.MaxEntries, l.Count, "rename does not grow the list");
    }

    // v3.6.0 menu pagination: the arithmetic the menu relies on for PageCount and
    // for pulling the view back when a page empties out. perPage is 8 = the row
    // count the window layout was verified against (WaystoneGui.Rows).
    private static void TestPaging()
    {
        Section("Menu pages");

        const int per = 8;   // WaystoneGui.Rows -- the row count the window was verified at

        Eq(1, WaystoneCore.PageCount(0, per), "no stones still needs one page");
        Eq(1, WaystoneCore.PageCount(1, per), "one stone fits on page 1");
        Eq(1, WaystoneCore.PageCount(8, per), "exactly one page is full");
        Eq(2, WaystoneCore.PageCount(9, per), "the ninth stone opens page 2");
        Eq(2, WaystoneCore.PageCount(16, per), "16 stones, still two pages");
        Eq(3, WaystoneCore.PageCount(17, per), "17 stones need a third page");
        Eq((WaystoneCore.MaxEntries + per - 1) / per, WaystoneCore.PageCount(WaystoneCore.MaxEntries, per),
            "the save cap fits in the pages it implies");

        Eq(0, WaystoneCore.ClampPage(0, 0, per), "empty list clamps to page 1");
        Eq(2, WaystoneCore.ClampPage(5, 17, per), "17 stones: an out-of-range index clamps to the last page");
        Eq(1, WaystoneCore.ClampPage(1, 17, per), "a valid page is left alone");
        Eq(0, WaystoneCore.ClampPage(-3, 17, per), "negative index clamps to page 1");
        Eq(0, WaystoneCore.ClampPage(1, 8, per), "one page only: any index clamps back to 1");

        // the concrete regression: last page holds one stone, that stone is removed
        Eq(2, WaystoneCore.ClampPage(2, 17, per), "17 stones: last page is index 2");
        Eq(1, WaystoneCore.ClampPage(2, 16, per), "16 stones after the delete: 2 pages, so the view falls back to page 2 of 2");

        // first page still 8 rows, so the wrap-around arithmetic must not shift it
        Eq(0, WaystoneCore.ClampPage(0, 9, per), "page 1 stays page 1 after a delete on page 2");

        Eq(1, WaystoneCore.PageCount(3, 0), "perPage<=0 is defensive: never zero pages");
        Eq(0, WaystoneCore.ClampPage(4, 3, 0), "perPage<=0 is defensive: index stays in range");

        // The row window the menu actually slices out of the list: page p shows
        // entries [p*per, p*per+per), and the last page is the only short one.
        Eq(0, FirstRow(0, per), "page 1 starts at entry 0");
        Eq(8, FirstRow(1, per), "page 2 starts at the ninth stone");
        Eq(16, LastRowStart(17, per), "17 stones: the last page starts at entry 16");
        Eq(1, RowCount(17, per, 2), "17 stones: page 3 carries the single leftover");
        Eq(8, RowCount(16, per, 1), "16 stones: page 2 is full");
        Eq(8, RowCount(9, per, 0), "9 stones: page 1 keeps its 8 rows");
        Eq(0, RowCount(0, per, 0), "empty list draws no rows");
        Eq(0, RowCount(0, per, 8), "an index past the end draws no rows either");
    }

    private static int FirstRow(int _page, int _per)
    {
        return _page * _per;
    }

    private static int LastRowStart(int _count, int _per)
    {
        return (WaystoneCore.PageCount(_count, _per) - 1) * _per;
    }

    // The same slice RebuildRows() computes: start = page*per, end clamped to count.
    private static int RowCount(int _count, int _per, int _page)
    {
        int start = _page * _per;
        if (start > _count)
        {
            start = _count;
        }
        int end = start + _per;
        if (end > _count)
        {
            end = _count;
        }
        return end - start;
    }
}
