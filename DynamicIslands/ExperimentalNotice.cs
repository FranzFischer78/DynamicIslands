using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DynamicIslands.Editor
{
	/// <summary>
	/// The main menu's "EARLY STABLE RELEASE" box: the storylines are finished but need the players' feedback, so they are
	/// asked to report every issue they see on the Custom Islands Discord. It starts on the right
	/// half of Raft's main menu, clear of the menu buttons and the New Game box, and can be dragged anywhere (the place is
	/// remembered). Its buttons lead to help: the Discord server, the guide (PDF), Report a problem and Check for updates (the
	/// mod's raftmodding.com page; with "Check automatically" ticked it asks on every start - UP1). "Got it" folds it
	/// into a slim bar with those buttons (Show opens it again); the X closes it altogether (Franz, 2026-10-17), and then
	/// only a small "Custom Islands: help" link in the menu's bottom right corner is left, which opens it again. Both are
	/// remembered for this version of the mod only (Mods\DynamicIslands\notice.txt), so a new version shows the whole box again.
	/// </summary>
	public static class ExperimentalNotice
	{
		public const string PanelName = "CustomIslands_ExperimentalNotice";
		public const string Header = "EARLY STABLE RELEASE";
		public static readonly string[] Points =
		{
			"The storylines are finished, but they may still need fixes and improvements.",
			"We still need your feedback to get everything right.",
			"Please report every issue you see in the Custom Islands Discord channel.",
		};
		const string FileName = "notice.txt";
		/// <summary>Where the box starts: its top middle, as a part of the menu's width and height (then moved right, or up,
		/// as far as it takes to keep clear of the New Game box on narrower screens).</summary>
		static readonly Vector2 StartSpot = new Vector2(0.64f, 0.8f);
		/// <summary>The player dragged it (or a saved place was used): it stays there instead of its start.</summary>
		static bool dragged;
		const float Width = 760f; // (the button row needs ~714 inside the 18+18 padding)

		static RectTransform panel, body;
		static Button toggle, discordButton, guideButton, reportButton, updatesButton, closeButton, helpLink, autoBox;
		/// <summary>Where Check for updates starts in the button row (Discord 104 + Guide 124 + Report 164 + 3 gaps of 6): the
		/// Check automatically box sits under it.</summary>
		const float AutoRowIndent = 410f;
		/// <summary>The X was pressed (for this version): the box is gone, the help link shows instead.</summary>
		static bool closed;

		public static RectTransform Panel { get { return panel; } }
		public static bool Folded { get { return body != null && !body.gameObject.activeSelf; } }
		/// <summary>Out of the way: another window of the main menu is open (the box is never shown over one).</summary>
		public static bool Hidden { get { return panel != null && !panel.gameObject.activeSelf; } }
		public static Button Toggle { get { return toggle; } }
		public static Button DiscordButton { get { return discordButton; } }
		public static Button GuideButton { get { return guideButton; } }
		public static Button ReportButton { get { return reportButton; } }
		public static Button UpdatesButton { get { return updatesButton; } }
		/// <summary>The "Check automatically" tick box under Check for updates (UP1).</summary>
		public static Button AutoCheckBox { get { return autoBox; } }
		public static Button CloseButton { get { return closeButton; } }
		/// <summary>The small link left on the menu while the box is closed: opens the box again.</summary>
		public static Button HelpLink { get { return helpLink; } }
		public const string HelpLinkName = "CustomIslands_HelpLink";
		/// <summary>The X closed the box (this version): only the help link is on the menu.</summary>
		public static bool Closed { get { return closed; } }
		/// <summary>Whether the X was pressed for this version.</summary>
		public static bool ClosedThisVersion { get { return Read("closed") == Version; } }

		/// <summary>The mod's version (modinfo.json), for the box's line and for remembering "Got it".</summary>
		static string version;
		public static string Version
		{
			get
			{
				// (the mod's own modinfo.json, shipped in the .rmod - read once: the library asks for every entry it lists)
				if (version != null) return version;
				try
				{
					byte[] b = RaftIslands.ModFile("modinfo.json");
					System.Text.RegularExpressions.Match m = b != null ? System.Text.RegularExpressions.Regex.Match(System.Text.Encoding.UTF8.GetString(b), "\"version\"\\s*:\\s*\"([^\"]+)\"") : null;
					if (m != null && m.Success) version = m.Groups[1].Value;
					return version ?? "?";
				}
				catch { return "?"; }
			}
		}

		static string FilePath { get { return Path.Combine(DynamicIslands.assetpath, FileName); } }

		/// <summary>notice.txt's value for a key (seen = the version "Got it" was pressed for, place = where the box was dragged (from the middle of the menu)).</summary>
		static string Read(string key)
		{
			try
			{
				if (!File.Exists(FilePath)) return null;
				string line = File.ReadAllLines(FilePath).Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(key + "="));
				return line != null ? line.Substring(key.Length + 1) : null;
			}
			catch { return null; }
		}

		static void Write(string key, string value)
		{
			try
			{
				Directory.CreateDirectory(DynamicIslands.assetpath);
				var lines = File.Exists(FilePath) ? File.ReadAllLines(FilePath).Where(l => l.Trim().Length > 0 && !l.Trim().StartsWith(key + "=")).ToList() : new System.Collections.Generic.List<string>();
				if (value != null) lines.Add(key + "=" + value);
				if (lines.Count == 0) { if (File.Exists(FilePath)) File.Delete(FilePath); }
				else SafeFile.WriteAllText(FilePath, string.Join("\n", lines.ToArray()) + "\n");
			}
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] Could not write " + FilePath + ": " + e.Message); }
		}

		/// <summary>Whether "Got it" was pressed for this version.</summary>
		public static bool SeenThisVersion { get { return Read("seen") == Version; } }

		static void Remember(bool seen) { Write("seen", seen ? Version : null); }

		/// <summary>The main menu appeared (DynamicIslands.HookUI): the box on its canvas, once.</summary>
		public static void Show(Transform mainMenuCanvas)
		{
			if (mainMenuCanvas == null || mainMenuCanvas.Find(PanelName) != null) return;
			try { Build(mainMenuCanvas); }
			catch (Exception e) { Debug.LogWarning("[CUSTOM ISLANDS] The experimental release box: " + e); }
		}

		static void Build(Transform canvas)
		{
			panel = UIKit.Panel(canvas, PanelName, new RectOffset(18, 18, 12, 14), 8f);
			panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f); // (positions from the middle of the menu)
			panel.pivot = new Vector2(0.5f, 1f);
			panel.anchoredPosition = Vector2.zero;
			panel.sizeDelta = new Vector2(Width, 0f);
			panel.gameObject.AddComponent<Dragger>();
			UIKit.Hint(panel.gameObject, "Drag the box to move it");

			// (the header alone on its line, as large as fits: Raft's title font is wide)
			Text title = UIKit.Label(panel, Header, 30, UIKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold, "Title");
			UIKit.UseTitleFont(title);
			title.horizontalOverflow = HorizontalWrapMode.Wrap;
			title.resizeTextForBestFit = true;
			title.resizeTextMinSize = 12;
			title.resizeTextMaxSize = title.fontSize;
			UIKit.Size(title.gameObject, -1, 36);

			body = UIKit.Rect("Body", panel);
			UIKit.Vertical(body.gameObject, 5f, new RectOffset(0, 0, 0, 0));
			Text intro = UIKit.Label(body, "This is an early stable release of Custom Islands (version " + Version + "). Please keep in mind:", 16, UIKit.TextColor, TextAnchor.UpperLeft, FontStyle.Normal, "Intro");
			intro.horizontalOverflow = HorizontalWrapMode.Wrap;
			UIKit.Size(intro.gameObject, -1, 42); // (two lines)
			for (int i = 0; i < Points.Length; i++)
			{
				Text t = UIKit.Label(body, "•  " + Points[i], 17, UIKit.TextColor, TextAnchor.UpperLeft, FontStyle.Normal, "Point" + i);
				t.horizontalOverflow = HorizontalWrapMode.Wrap;
				UIKit.Size(t.gameObject, -1, 24);
			}
			Text advice = UIKit.Label(body, "Back up the worlds you care about (Raft keeps them in AppData\\LocalLow\\Redbeet Interactive\\Raft\\User). " +
				"New here? The guide shows you around. Found a problem, or have a question? Report it, or ask on the Custom Islands Discord.", 13, UIKit.TextMuted, TextAnchor.UpperLeft, FontStyle.Italic, "Advice");
			advice.horizontalOverflow = HorizontalWrapMode.Wrap;
			UIKit.Size(advice.gameObject, -1, 54);

			// (the help buttons stay on the folded bar too)
			RectTransform buttons = UIKit.Row(panel, 32f, 6f, "Buttons");
			discordButton = UIKit.Button(buttons, "Discord", () => HelpLinks.Open(HelpLinks.Discord), "The Custom Islands Discord server: questions, islands, news", 104, 32f, 14);
			discordButton.name = "Discord";
			DiscordLook(discordButton);
			guideButton = UIKit.Button(buttons, "Guide (PDF)", HelpLinks.OpenGuide, "The illustrated guide: installing, sailing, the editor, world plans, playing together", 124, 32f, 14);
			guideButton.name = "Guide";
			reportButton = UIKit.Button(buttons, "Report a problem", InfoWindow.OpenReport, "How to report a problem, on GitHub or Discord", 164, 32f, 14);
			reportButton.name = "Report";
			updatesButton = UIKit.Button(buttons, "Check for updates", CheckForUpdates, "Asks raftmodding.com for the newest version of Custom Islands (this is " + Version + ")", 150, 32f, 14);
			updatesButton.name = "Updates";
			UIKit.Label(buttons, "", 12);
			// (Check automatically, under Check for updates: the button row has no room left beside it - UP1)
			RectTransform autoRow = UIKit.Row(panel, 20f, 6f, "AutoRow");
			UIKit.Size(UIKit.Label(autoRow, "", 12, null, TextAnchor.MiddleLeft, FontStyle.Normal, "Gap").gameObject, AutoRowIndent, 20f);
			autoBox = UIKit.Check(autoRow, "Check automatically", () => AutoCheck = !AutoCheck,
				"Each time Raft starts, ask raftmodding.com for a newer Custom Islands and tell you when there is one", 20f, 12);
			autoBox.name = "AutoCheck";
			UIKit.Size(autoBox.gameObject, 170f, 20f);
			UIKit.SetCheck(autoBox, AutoCheck);
			UIKit.Label(autoRow, "", 12);
			toggle = UIKit.Button(buttons, "", Flip, null, 92, 32f, 14);
			toggle.name = "Toggle";
			UIKit.Primary(toggle);
			// (the X in the box's top right corner, out of the layout: open or folded, it stays there)
			closeButton = UIKit.Button(panel, "X", Close, "Close this box (until the next version of Custom Islands). The help link in the bottom right corner opens it again", 32, 32f, 14);
			closeButton.name = "Close";
			UIKit.Ensure<LayoutElement>(closeButton.gameObject).ignoreLayout = true;
			RectTransform xr = (RectTransform)closeButton.transform;
			xr.anchorMin = xr.anchorMax = xr.pivot = new Vector2(1f, 1f);
			xr.sizeDelta = new Vector2(32f, 32f);
			xr.anchoredPosition = new Vector2(-10f, -10f);
			xr.SetAsLastSibling();
			BuildHelpLink(canvas);
			SetFolded(SeenThisVersion);
			SetClosed(ClosedThisVersion);
			dragged = false;
			PlaceStart();
			PlaceSaved();
			// (on the menu's canvas, not the box: it keeps looking while the box is hidden)
			if (canvas.GetComponent<Watcher>() == null) canvas.gameObject.AddComponent<Watcher>();
			Debug.Log("[CUSTOM ISLANDS] Release notice shown" + (closed ? " (closed for " + Version + ": the help link only)" : Folded ? " (folded: seen for " + Version + ")" : ""));
		}

		/// <summary>Discord's blue, white lettering, and a slow pulse, so new players see where the community is.</summary>
		static void DiscordLook(Button b)
		{
			Image img = b.targetGraphic as Image;
			if (img != null)
			{
				img.sprite = UIKit.Rounded(6);
				img.type = img.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
				img.pixelsPerUnitMultiplier = 1f;
				img.color = DiscordBlue;
			}
			ColorBlock cb = b.colors;
			cb.normalColor = Color.white; cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f); cb.pressedColor = new Color(0.8f, 0.8f, 0.85f);
			cb.selectedColor = cb.normalColor; cb.colorMultiplier = 1f;
			b.colors = cb;
			Transform border = b.transform.Find("Border");
			if (border != null) border.GetComponent<Image>().color = Color.clear;
			Text t = UIKit.LabelOf(b);
			if (t != null)
			{
				t.color = Color.white;
				Shadow s = t.GetComponent<Shadow>() ?? t.gameObject.AddComponent<Shadow>();
				s.effectColor = new Color(0.1f, 0.12f, 0.35f, 0.9f);
			}
			if (b.GetComponent<Pulse>() == null) b.gameObject.AddComponent<Pulse>();
		}

		/// <summary>Discord's own blue (#5865F2).</summary>
		public static readonly Color DiscordBlue = new Color(0.345f, 0.396f, 0.949f);

		/// <summary>Grows a little and glows brighter, then back, every 1.6 s (unscaled time: the menu may be paused).</summary>
		public class Pulse : MonoBehaviour
		{
			Image img;
			void Awake() { img = GetComponent<Button>().targetGraphic as Image; }
			void Update()
			{
				float k = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 1.6f);
				transform.localScale = Vector3.one * (1f + 0.07f * k);
				if (img != null) img.color = Color.Lerp(DiscordBlue, new Color(0.52f, 0.58f, 1f), k);
			}
			void OnDisable() { transform.localScale = Vector3.one; if (img != null) img.color = DiscordBlue; }
		}

		/// <summary>The small "Custom Islands: help" link in the menu's bottom right corner, shown while the box is closed.</summary>
		static void BuildHelpLink(Transform canvas)
		{
			Transform old = canvas.Find(HelpLinkName);
			if (old != null) UnityEngine.Object.Destroy(old.gameObject);
			helpLink = UIKit.Button(canvas, "Custom Islands: help", Reopen, "The release notice again: the Discord, the guide (PDF) and Report a problem", 170, 26f, 12);
			helpLink.name = HelpLinkName;
			var r = (RectTransform)helpLink.transform;
			r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
			r.anchoredPosition = new Vector2(-12f, 12f);
			r.sizeDelta = new Vector2(170f, 26f);
			helpLink.gameObject.SetActive(false);
		}

		/// <summary>The X: the box closes and stays closed for this version; the help link opens it again.</summary>
		public static void Close()
		{
			SetClosed(true);
			Write("closed", Version);
		}

		/// <summary>The help link: the box again (folded as it was), and it stays open on the next start.</summary>
		public static void Reopen()
		{
			SetClosed(false);
			Write("closed", null);
		}

		/// <summary>Check for updates: a box that asks raftmodding.com for the newest version (the version.txt RML reads too) and
		/// says whether this one is it, with a button to the mod's page (where new versions come out; the mod never updates itself).</summary>
		public static void CheckForUpdates()
		{
			LastUpdateCheck = null;
			InfoWindow.Open("Check for updates", "You have Custom Islands " + Version + ".\n\nAsking raftmodding.com for the newest version...", UpdateChoices());
			if (DynamicIslands.instance != null) DynamicIslands.instance.StartCoroutine(AskNewest());
		}

		/// <summary>Tests: what the last check found (null while it asks): "newest", "newer X" or "failed".</summary>
		public static string LastUpdateCheck;

		static InfoWindow.Choice[] UpdateChoices()
		{
			return new[]
			{
				new InfoWindow.Choice("Open the mod's page", () => { HelpLinks.Open(HelpLinks.ModPage); InfoWindow.SetStatus("Opened raftmodding.com in your browser"); }, "The mod's page on raftmodding.com, where new versions come out", true),
				new InfoWindow.Choice("Close", InfoWindow.Close, "Close this box (Esc)"),
			};
		}

		/// <summary>What raftmodding.com said: the newest version, or why there is none.</summary>
		class Answer { public string Newest, Error; }

		/// <summary>Tests: raftmodding.com's answer faked, no network (UP1): TestReply is the text it sends, TestError a request
		/// that failed (offline, a timeout). Both null: the real site.</summary>
		public static string TestReply, TestError;
		/// <summary>Tests: another address asked for real (an unreachable one: the offline case through the real request).</summary>
		public static string TestUrl;
		/// <summary>Tests: act as if the main menu was left (a world loading).</summary>
		public static bool TestMenuLeft;
		/// <summary>The check on start waits at most this long for raftmodding.com (the button: 15 s).</summary>
		public const int StartTimeout = 8;

		/// <summary>Asks raftmodding.com for the newest version (the version.txt RML reads too; 15 s at most, never blocking:
		/// a coroutine waits for it). Used by Check for updates and by the check on start.</summary>
		static IEnumerator FetchNewest(Answer a, int timeout = 15)
		{
			if (TestReply != null || TestError != null)
			{
				yield return null;
				if (TestError != null) a.Error = TestError; else ParseNewest(TestReply, a);
				yield break;
			}
			using (UnityWebRequest req = UnityWebRequest.Get(TestUrl ?? HelpLinks.VersionUrl))
			{
				req.timeout = timeout;
				yield return req.SendWebRequest();
				if (req.result != UnityWebRequest.Result.Success) a.Error = req.error;
				else ParseNewest(req.downloadHandler.text, a);
			}
		}

		/// <summary>The answer is a version number ("3.1", "3.0.1"); anything else (a web page, an error text - the site
		/// changed) is "an unexpected answer".</summary>
		static void ParseNewest(string text, Answer a)
		{
			string newest = (text ?? "").Trim();
			if (newest.Length == 0 || newest.Length > 20 || !System.Text.RegularExpressions.Regex.IsMatch(newest, @"^\d+(\.[0-9A-Za-z\-]+)*$")) a.Error = "an unexpected answer";
			else a.Newest = newest;
		}

		static IEnumerator AskNewest()
		{
			var a = new Answer();
			yield return FetchNewest(a);
			string newest = a.Newest, error = a.Error;
			string text;
			if (newest == null)
			{
				LastUpdateCheck = "failed";
				text = "You have Custom Islands " + Version + ".\n\nCould not reach raftmodding.com (" + error + "). The mod's page shows the newest version.";
			}
			else if (CompareVersions(newest, Version) > 0)
			{
				LastUpdateCheck = "newer " + newest;
				text = "<b>Custom Islands " + newest + " is out</b> (you have " + Version + ").\n\n" +
					"Download it from the mod's page on raftmodding.com and put the .rmod in Raft's mods folder in place of this one, " +
					"or let the Raft Mod Loader update it. Back up the worlds you care about first.";
			}
			else
			{
				LastUpdateCheck = "newest";
				text = "<b>You have the newest version</b> of Custom Islands (" + Version + ", the newest on raftmodding.com is " + newest + ").";
			}
			Debug.Log("[CUSTOM ISLANDS] Check for updates: " + LastUpdateCheck + (error != null ? " (" + error + ")" : ""));
			// (only while the box still shows this check: it may have been closed, or another box opened)
			if (InfoWindow.IsOpen && InfoWindow.ButtonNamed("Open the mod's page") != null)
				InfoWindow.Open("Check for updates", text, UpdateChoices());
		}

		#region The check on start (UP1)

		/// <summary>"Check automatically" (the tick box under Check for updates): on by default, notice.txt autocheck=off when
		/// unticked. Kept for every version.</summary>
		public static bool AutoCheck
		{
			get { return Read("autocheck") != "off"; }
			set { Write("autocheck", value ? null : "off"); if (autoBox != null) UIKit.SetCheck(autoBox, value); }
		}

		/// <summary>The version the player said "Don't show again for this version" for (notice.txt skip=); a newer one shows again.</summary>
		public static string SkippedVersion { get { return Read("skip"); } set { Write("skip", value); } }

		/// <summary>The check on start was made in this game start (it is made once).</summary>
		public static bool StartCheckMade { get { return startAsked; } }
		static bool startAsked;

		/// <summary>Tests: what the check on start found, null while it asks: "off", "failed", "newest", "skipped X",
		/// "dev X" (a dev build: logged, no popup), "told X" (the popup shown) or "left X" (the menu was left before it could show).</summary>
		public static string LastStartCheck;

		/// <summary>Tests: the popup shows in a dev build too (dev builds only log it, so a Raft run by the tests never has
		/// a box over the menu when the site has a newer version).</summary>
		public static bool PopupForTests;

		static bool DevBuild { get { return typeof(ExperimentalNotice).Assembly.GetType("DynamicIslands.DevTests") != null; } }

		/// <summary>
		/// The main menu appeared (DynamicIslands.HookUI): with Check automatically ticked, asks raftmodding.com for the
		/// newest version once per game start, in a coroutine (nothing waits for it). A newer one than this mod's
		/// (modinfo.json) shows a popup on the menu (never in a world), unless the player said "Don't show again" for that
		/// version. Offline, a timeout or a changed page: one log line and nothing else. again: tests, once more.
		/// Whether a check started.
		/// </summary>
		public static bool CheckOnStart(bool again = false)
		{
			if (!AutoCheck) { if (!startAsked || again) { LastStartCheck = "off"; Debug.Log("[CUSTOM ISLANDS] Update check on start: off (Check automatically unticked)"); } startAsked = true; return false; }
			if (startAsked && !again) return false;
			if (DynamicIslands.instance == null) return false;
			startAsked = true;
			LastStartCheck = null;
			DynamicIslands.instance.StartCoroutine(StartCheckRoutine());
			return true;
		}

		static IEnumerator StartCheckRoutine()
		{
			var a = new Answer();
			yield return FetchNewest(a, StartTimeout);
			string newest = a.Newest;
			if (newest == null) { StartCheckDone("failed", "could not ask raftmodding.com (" + a.Error + ")"); yield break; }
			if (CompareVersions(newest, Version) <= 0) { StartCheckDone("newest", "this is the newest version (" + Version + ", raftmodding.com has " + newest + ")"); yield break; }
			if (SkippedVersion == newest) { StartCheckDone("skipped " + newest, newest + " is out (this is " + Version + "): not shown, the player chose \"Don't show again\" for it"); yield break; }
			if (DevBuild && !PopupForTests) { StartCheckDone("dev " + newest, newest + " is out (this is " + Version + "): a dev build, no popup"); yield break; }
			// (on the main menu, when no other window is open - Raft's boxes, an info box such as a failed patch's: never over one)
			while (OnMenu() && OtherWindow() != null) yield return new WaitForSecondsRealtime(0.5f);
			if (!OnMenu()) { StartCheckDone("left " + newest, newest + " is out (this is " + Version + "): not shown, the main menu was left"); yield break; }
			ShowNewer(newest);
			StartCheckDone("told " + newest, newest + " is out (this is " + Version + "): told the player");
			// (it only informs: when the player starts or joins a world with it still open, it closes - never over a game)
			string title = InfoWindow.Title;
			while (InfoWindow.IsOpen && InfoWindow.Title == title && OnMenu()) yield return new WaitForSecondsRealtime(0.25f);
			if (InfoWindow.IsOpen && InfoWindow.Title == title) InfoWindow.Close();
		}

		static bool OnMenu() { return !TestMenuLeft && PlaceableCatalog.InMainMenu(); }

		/// <summary>The check on start's one log line.</summary>
		static void StartCheckDone(string result, string line)
		{
			LastStartCheck = result;
			Debug.Log("[CUSTOM ISLANDS] Update check on start: " + line);
		}

		/// <summary>The popup: the new version, the mod's page, and Don't show again for this version.</summary>
		static void ShowNewer(string newest)
		{
			InfoWindow.Open("A new version of Custom Islands",
				"<b>Custom Islands " + newest + " is out</b> (you have " + Version + ").\n\n" +
				"Get it from the mod's page: " + HelpLinks.ModPage + "\n" +
				"Put the new .rmod in Raft's mods folder in place of this one. Back up the worlds you care about first.\n" +
				"<size=13><i>" + RmlTip + "</i></size>\n\n" +
				"<size=13><i>Untick \"Check automatically\" on the Custom Islands box to stop looking on every start.</i></size>",
				new InfoWindow.Choice("Open the mod's page", () => { HelpLinks.Open(HelpLinks.ModPage); InfoWindow.SetStatus("Opened raftmodding.com in your browser"); }, "The mod's page on raftmodding.com, where new versions come out", true),
				new InfoWindow.Choice(DontShowAgain, () => { SkippedVersion = newest; InfoWindow.Close(); }, "No more notices about " + newest + " (a newer version shows one again)"),
				new InfoWindow.Choice("Close", InfoWindow.Close, "Close this box (Esc); it shows again on the next start"));
		}

		public const string DontShowAgain = "Don't show again for this version";
		/// <summary>A suggestion, not a promise: Raft Mod Loader's mods menu may update mods (user, 11-06).</summary>
		public const string RmlTip = "Tip: you may be able to update from the Raft Mod Loader's mods menu.";

		#endregion

		/// <summary>Compares "3.0", "3.0.1", "3.1" part by part as numbers; text that isn't numbers compares as text.</summary>
		public static int CompareVersions(string a, string b)
		{
			string[] x = a.Split('.'), y = b.Split('.');
			for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
			{
				string p = i < x.Length ? x[i].Trim() : "0", q = i < y.Length ? y[i].Trim() : "0";
				int m, n;
				int c = int.TryParse(p, out m) && int.TryParse(q, out n) ? m.CompareTo(n) : string.Compare(p, q, StringComparison.OrdinalIgnoreCase);
				if (c != 0) return c;
			}
			return 0;
		}

		static void SetClosed(bool c)
		{
			closed = c;
			if (panel == null) return;
			bool free = OtherWindow() == null;
			panel.gameObject.SetActive(!c && free);
			if (helpLink != null) helpLink.gameObject.SetActive(c && free);
			if (!c) KeepOnScreen();
		}

		/// <summary>"Got it" folds the box and remembers it for this version; the folded bar's "Show" opens it again.</summary>
		public static void Flip()
		{
			bool fold = !Folded;
			SetFolded(fold);
			Remember(fold);
		}

		static void SetFolded(bool folded)
		{
			if (body == null || toggle == null) return;
			body.gameObject.SetActive(!folded);
			UIKit.LabelOf(toggle).text = folded ? "Show" : "Got it";
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			KeepOnScreen();
		}

		#region Out of the way of other windows

		/// <summary>
		/// Another window of the main menu is open: one of Raft's (every MenuBox - New Game, Load World, Settings, Join,
		/// Credits, Delete, Exit...) or the mod's (World settings, the island list, the island library, export and import,
		/// an info box, a list or a prompt, the editor's loading box). What it is, or null.
		/// </summary>
		public static string OtherWindow()
		{
			foreach (MenuBox b in boxes) if (b != null && b.IsOpen) return b.GetType().Name;
			if (WorldSettingsWindow.IsOpen) return "World settings";
			if (IslandPickerWindow.IsOpen) return "Choose islands";
			if (LibraryWindow.IsOpen) return "Island library";
			if (LibraryExportWindow.IsOpen) return "Export";
			if (LibraryImportWindow.IsOpen) return "Import";
			if (InfoWindow.IsOpen) return "Info box";
			if (ChoiceWindow.IsOpen) return "List";
			if (TextPromptWindow.IsOpen) return "Prompt";
			if (EditorLoadingBox.Showing) return "Editor loading";
			return null;
		}

		static MenuBox[] boxes = new MenuBox[0];
		static float nextLook;

		/// <summary>Every frame on the main menu: the box hides while another window is open, and comes back after.</summary>
		class Watcher : MonoBehaviour
		{
			void Update()
			{
				if (panel == null) return;
				// (Raft's boxes found again now and then: closed ones are inactive, so inactive ones count. Every object is
				// searched: once they are found, every 15 s - or at once when one is gone)
				if (Time.unscaledTime >= nextLook || Array.Exists(boxes, b => b == null))
				{
					boxes = Resources.FindObjectsOfTypeAll<MenuBox>().Where(b => b != null && b.gameObject.scene.IsValid()).ToArray();
					nextLook = Time.unscaledTime + (boxes.Length > 0 ? 15f : 1f);
				}
				bool free = OtherWindow() == null, show = free && !closed;
				if (panel.gameObject.activeSelf != show) panel.gameObject.SetActive(show);
				if (helpLink != null && helpLink.gameObject.activeSelf != (free && closed)) helpLink.gameObject.SetActive(free && closed);
			}
		}

		#endregion

		#region Moving it

		/// <summary>Moves the box (a drag, or tests), kept on the screen, and remembers where.</summary>
		public static void MoveBy(Vector2 delta)
		{
			if (panel == null) return;
			dragged = true;
			panel.anchoredPosition += delta;
			KeepOnScreen();
			Vector2 p = panel.anchoredPosition;
			Write("place", p.x.ToString("0", CultureInfo.InvariantCulture) + "," + p.y.ToString("0", CultureInfo.InvariantCulture));
		}

		/// <summary>Back where it starts (forgets the dragged place).</summary>
		public static void ResetPlace()
		{
			if (panel == null) return;
			dragged = false;
			PlaceStart();
			Write("place", null);
		}

		/// <summary>Where the player dragged the box ("x,y", null = where it starts): tests keep it and put it back.</summary>
		public static string SavedPlace { get { return Read("place"); } set { Write("place", value); } }

		/// <summary>The box where it starts, then moved to the saved place (if any).</summary>
		public static void ApplySavedPlace()
		{
			if (panel == null) return;
			dragged = false;
			PlaceStart();
			PlaceSaved();
		}

		static void PlaceSaved()
		{
			string pos = Read("place");
			if (pos == null) return;
			string[] xy = pos.Split(',');
			float x, y;
			if (xy.Length == 2 && float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
			{
				dragged = true;
				panel.anchoredPosition = new Vector2(x, y);
				KeepOnScreen();
			}
		}

		/// <summary>Where the box starts: right of the middle, clear of the New Game box's controls (measured, since Raft
		/// scales its menu with the screen's height); where there is no room beside it, at the top of the menu.</summary>
		static void PlaceStart()
		{
			var area = panel != null ? panel.parent as RectTransform : null;
			if (area == null) return;
			Canvas.ForceUpdateCanvases();
			Rect a = area.rect, r = panel.rect;
			float half = r.width / 2f;
			float x = a.xMin + a.width * StartSpot.x, top = a.yMin + a.height * StartSpot.y;
			Transform box = area.Find("New Game Box");
			float boxRight = float.MinValue;
			if (box != null)
			{
				var c = new Vector3[4];
				foreach (Selectable s in box.GetComponentsInChildren<Selectable>(true))
				{
					((RectTransform)s.transform).GetWorldCorners(c);
					for (int i = 0; i < 4; i++) boxRight = Mathf.Max(boxRight, area.InverseTransformPoint(c[i]).x);
				}
			}
			if (boxRight > float.MinValue && x - half < boxRight + 20f)
			{
				x = Mathf.Min(boxRight + 20f + half, a.xMax - 8f - half);
				if (x - half < boxRight + 20f) top = a.yMax - 60f; // (no room beside it: above it, at the top right)
			}
			panel.anchoredPosition = new Vector2(x, top) - a.center;
			KeepOnScreen();
			lastScreen = new Vector2(Screen.width, Screen.height);
			lastHeight = r.height;
		}

		static Vector2 lastScreen;
		static float lastHeight;

		/// <summary>The whole box inside the menu (another screen size, folding, a drag too far).</summary>
		public static void KeepOnScreen()
		{
			var area = panel != null ? panel.parent as RectTransform : null;
			if (area == null) return;
			Canvas.ForceUpdateCanvases();
			Rect a = area.rect, r = panel.rect;
			// (the panel's corners in the parent's space: anchor point + position + its rect)
			Vector2 anchorPoint = new Vector2(a.xMin + a.width * panel.anchorMin.x, a.yMin + a.height * panel.anchorMin.y);
			Vector2 p = panel.anchoredPosition;
			float left = anchorPoint.x + p.x + r.xMin, right = anchorPoint.x + p.x + r.xMax;
			float bottom = anchorPoint.y + p.y + r.yMin, top = anchorPoint.y + p.y + r.yMax;
			// (too far right or up: back in; then too far left or down wins, so the header and buttons are never cut off)
			if (right > a.xMax - 4f) p.x -= right - (a.xMax - 4f);
			if (left + p.x - panel.anchoredPosition.x < a.xMin + 4f) p.x = panel.anchoredPosition.x + a.xMin + 4f - left;
			if (top > a.yMax - 4f) p.y -= top - (a.yMax - 4f);
			if (bottom + p.y - panel.anchoredPosition.y < a.yMin + 4f && top + a.yMin + 4f - bottom <= a.yMax) p.y = panel.anchoredPosition.y + a.yMin + 4f - bottom;
			panel.anchoredPosition = p;
		}

		/// <summary>Drags the box by its surface (the buttons still click).</summary>
		class Dragger : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
		{
			public void OnBeginDrag(PointerEventData e) { dragged = true; }

			// (another screen size, or folded: its start again, unless the player put it somewhere)
			void LateUpdate()
			{
				if (dragged || panel == null) return;
				if (lastScreen != new Vector2(Screen.width, Screen.height) || Mathf.Abs(lastHeight - panel.rect.height) > 1f) PlaceStart();
			}

			public void OnDrag(PointerEventData e)
			{
				Canvas c = GetComponentInParent<Canvas>();
				float scale = c != null && c.rootCanvas != null ? c.rootCanvas.scaleFactor : 1f;
				panel.anchoredPosition += e.delta / Mathf.Max(0.01f, scale);
			}

			public void OnEndDrag(PointerEventData e) { MoveBy(Vector2.zero); }
		}

		#endregion
	}
}
