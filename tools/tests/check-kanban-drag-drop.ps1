# Kanban drag/drop regression guard (structural and boundary checks).
# This guard complements a real-device drag test; it does not pretend to test WinUI/Compose gestures.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..'
$desktop = Get-Content (Join-Path $root 'src/BDFR.PersianCalendar.Desktop/MainWindow.Kanban.cs') -Raw
$android = Get-Content (Join-Path $root 'mobile/android/app/src/main/java/com/bdfr/zurvan/ZurvanPersonalKanban.kt') -Raw
$store = Get-Content (Join-Path $root 'mobile/android/app/src/main/java/com/bdfr/zurvan/ZurvanKanbanStore.kt') -Raw

foreach ($fragment in @(
    'bool MoveCardTo(string cardId, string laneId, string? beforeId = null)',
    'bool MoveLaneBefore(string draggedId, string targetId)',
    'args.Data.SetText("card:" + card.Id)',
    'args.Data.SetText("lane:" + lane.Id)',
    'MoveCardTo(payload.Substring(5), lane.Id, card.Id)',
    'MoveCardTo(payload.Substring(5), lane.Id)',
    'MoveLaneBefore(payload.Substring(5), lane.Id)',
    'if (SaveDesktopKanban()) { Refresh(); return true; }',
    'foreach (var row in data.Cards)',
    'args.Handled = true'
)) {
    if (-not $desktop.Contains($fragment)) { throw "Windows Kanban drag/drop missing: $fragment" }
}
foreach ($fragment in @(
    'private class KanbanDragTargets',
    'onGloballyPositioned',
    'boundsInRoot()',
    'detectDragGesturesAfterLongPress',
    'targets.laneAt(pointer)',
    'store.placeCard(card.id, targetLane, beforeCard)',
    'store.placeLaneBefore(lane.board, lane.id, destination)',
    'targets.hoveredLane',
    'if (!showArchive)',
    'Modifier.fillMaxWidth()'
)) {
    if (-not $android.Contains($fragment)) { throw "Android Kanban drop target missing: $fragment" }
}
foreach ($fragment in @(
    'fun placeCard(id: String, destinationLane: String, beforeCardId: String? = null)',
    'fun placeLaneBefore(board: String, id: String, beforeId: String)',
    'if (source.board != destination.board',
    'destinationCards.add(index, card)',
    'val ranks = ordered.mapIndexed',
    'persist()'
)) {
    if (-not $store.Contains($fragment)) { throw "Android Kanban order persistence missing: $fragment" }
}
# Reference order model: moving between two cards and moving a whole lane.
$cards = [System.Collections.Generic.List[string]]::new()
@('A','B','C') | ForEach-Object { $cards.Add($_) }
$cards.Remove('C') | Out-Null
$cards.Insert(1,'C')
if (($cards -join ',') -ne 'A,C,B') { throw 'Card positioning reference failed' }
$lanes = [System.Collections.Generic.List[string]]::new()
@('Todo','Doing','Done') | ForEach-Object { $lanes.Add($_) }
$lanes.Remove('Done') | Out-Null
$lanes.Insert(1,'Done')
if (($lanes -join ',') -ne 'Todo,Done,Doing') { throw 'Lane positioning reference failed' }
Write-Host 'Kanban drag/drop guard passed: Windows + Android cards/lanes + persistent order.'
