@{
    # Always compile the complete application; -Module selects tests, not dependencies.
    Overlay = @{ Sources = 'IntelOverlay.cs','PilotRows.cs','BucketAlerts.cs'; Tests = 'OverlayTests.cs','tests\BucketTests.cs' }
    Intel = @{ Sources = 'Chat.cs','ChannelIntel.cs','ChannelFilters.cs','Intel.cs','Ships.cs','HullMemory.cs','CovertRules.cs','SquadRules.cs'; Resources = 'Ships.tsv'; Tests = 'tests\IntelTests.cs' }
    DScan = @{ Sources = 'DScan.cs','DScanReports.cs'; Tests = 'tests\DScanTests.cs' }
    OCR = @{ Sources = 'Monitor.cs','ScreenLog.cs','CaptureGuard.cs','RosterCount.cs'; Tests = 'tests\OCRTests.cs' }
    Location = @{ Sources = 'Location.cs','Reports.cs'; Resources = 'Location.xaml'; Tests = 'tests\LocationTests.cs' }
    Sound = @{ Sources = 'SoundHistory.cs','SoundPolicy.cs','ActivityJournal.cs','KillLinks.cs'; Resources = 'SoundHistory.xaml'; Tests = 'tests\SoundTests.cs','tests\ActivityTests.cs' }
    Edge = @{ Sources = 'EdgeAlerts.cs'; Tests = 'tests\EdgeTests.cs' }
    Map = @{ Sources = 'Chart.cs','Projection.cs','Space.cs','World.cs','AtlasCards.cs'; Resources = 'Universe.tsv','TacticalMaps.tsv','Regions.tsv','WestA.tsv'; Tests = 'tests\MapTests.cs' }
    Bridges = @{ Sources = 'Bridges.cs','AuthorBridges.cs','Navigation.cs'; Resources = 'JumpBridges.json'; Tests = 'tests\BridgesTests.cs' }
    Workspace = @{ Sources = 'Workspace.cs','Themes.cs','Splash.cs','Desktop.cs'; Resources = 'Main.xaml','Slot.xaml','Tune.xaml','Sample.xaml','VIT.ico','VIT.xaml','Wordmark.xaml'; Tests = 'tests\WorkspaceTests.cs' }
    Welcome = @{ Sources = 'Manual.cs','LocalRisk.cs','RiskNotice.cs'; Resources = 'Welcome.xaml','Changes.xaml','About.xaml','HELP.md','.agents\collab\risk-notice.md,risk-notice.md'; Tests = 'tests\WelcomeTests.cs' }
    Threat = @{ Sources = 'Lookup.cs','PilotLinks.cs','Threat.cs','Notable.cs','BattleReport.cs'; Tests = 'tests\ThreatTests.cs' }
    Integration = @{ Sources = 'App.cs','Tactical.cs','Situation.cs'; Tests = 'tests\IntegrationTests.cs' }
    Covert = @{ Sources = 'CovertLedger.cs','CovertStats.cs','CovertKills.cs','ReviewPanel.cs'; Tests = 'CovertTests.cs','tests\KillTests.cs','tests\StatsTests.cs','tests\CovertSoundTests.cs','tests\LedgerTests.cs' }
    Update = @{ Sources = 'UpdateDownload.cs','UpdateInstall.cs'; Tests = 'tests\DownloadTests.cs','tests\UpdateTests.cs' }
    Favorites = @{ Sources = 'WatchEditor.cs','TagManager.cs'; Tests = 'tests\WatchEditorTests.cs','tests\FavoriteTests.cs' }
}
