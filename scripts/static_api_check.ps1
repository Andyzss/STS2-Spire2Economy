param(
    [string]$GamePath = "C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2"
)

$ErrorActionPreference = "Stop"
$assemblyPath = Join-Path $GamePath "data_sts2_windows_x86_64\sts2.dll"
if (-not (Test-Path -LiteralPath $assemblyPath)) {
    throw "sts2.dll not found: $assemblyPath"
}

$assembly = [System.Reflection.Assembly]::LoadFrom($assemblyPath)

function Require-Type([string]$name) {
    $type = $assembly.GetType($name)
    if ($null -eq $type) { throw "Missing type: $name" }
    return $type
}

function Require-Method([string]$typeName, [string]$methodName, [string[]]$parameterTypes) {
    $type = Require-Type $typeName
    [string[]]$expectedParameterTypes = @()
    if ($null -ne $parameterTypes) { $expectedParameterTypes = @($parameterTypes) }
    $method = $type.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Static,Instance") |
        Where-Object {
            $actualParameterTypes = @($_.GetParameters() | ForEach-Object { $_.ParameterType.FullName })
            $_.Name -eq $methodName -and
            ($actualParameterTypes -join ",") -eq ($expectedParameterTypes -join ",")
        } |
        Select-Object -First 1
    if ($null -eq $method) { throw "Missing method: $typeName.$methodName($($expectedParameterTypes -join ','))" }
}

function Require-Field([string]$typeName, [string]$fieldName, [string]$fieldType) {
    $type = Require-Type $typeName
    $field = $type.GetField($fieldName,
        [System.Reflection.BindingFlags]"Public,NonPublic,Static,Instance")
    if ($null -eq $field -or $field.FieldType.FullName -ne $fieldType) {
        throw "Missing field: $typeName.$fieldName ($fieldType)"
    }
}

Require-Method "MegaCrit.Sts2.Core.Entities.Merchant.MerchantEntry" "OnTryPurchaseUnsynchronized" @(
    "MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory", "System.Boolean")
Require-Type "MegaCrit.Sts2.Core.Entities.Merchant.MerchantPotionEntry" | Out-Null
Require-Method "MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory" "TryPurchaseEntryWithIdUnsynchronized" @("System.UInt32")
Require-Method "MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory" "Setup" @()
Require-Method "MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory" "GetDefaultPotionEntries" @(
    "MegaCrit.Sts2.Core.Entities.Players.Player")
Require-Method "MegaCrit.Sts2.Core.Multiplayer.Game.MerchantSynchronizer" "SetMerchantInventory" @(
    "MegaCrit.Sts2.Core.Entities.Players.Player", "MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory")
Require-Method "MegaCrit.Sts2.Core.Nodes.Rooms.NMerchantRoom" "OnProceedButtonReleased" @(
    "MegaCrit.Sts2.Core.Nodes.GodotExtensions.NButton")
Require-Method "MegaCrit.Sts2.Core.Nodes.Rooms.NStandardMerchantRoom" "get_AssetPaths" @()
Require-Method "MegaCrit.Sts2.Core.Commands.CardSelectCmd" "FromHand" @(
    "MegaCrit.Sts2.Core.GameActions.Multiplayer.PlayerChoiceContext",
    "MegaCrit.Sts2.Core.Entities.Players.Player",
    "MegaCrit.Sts2.Core.CardSelection.CardSelectorPrefs",
    ([Func[object, bool]].GetGenericTypeDefinition().MakeGenericType(
        (Require-Type "MegaCrit.Sts2.Core.Models.CardModel"), [bool])).FullName,
    "MegaCrit.Sts2.Core.Models.AbstractModel")
foreach ($merchantUiType in @(
    "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantCard",
    "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantRelic",
    "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantPotion",
    "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantCardRemoval")) {
    Require-Method $merchantUiType "UpdateVisual" @()
}
Require-Method "MegaCrit.Sts2.Core.Models.Relics.LordsParasol" "PurchaseEverything" @(
    "MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory")
Require-Method "MegaCrit.Sts2.Core.Models.Relics.TheCourier" "ShouldRefillMerchantEntry" @(
    "MegaCrit.Sts2.Core.Entities.Merchant.MerchantEntry",
    "MegaCrit.Sts2.Core.Entities.Players.Player")
Require-Method "MegaCrit.Sts2.Core.Models.Relics.MembershipCard" "ModifyMerchantPrice" @(
    "MegaCrit.Sts2.Core.Entities.Players.Player",
    "MegaCrit.Sts2.Core.Entities.Merchant.MerchantEntry",
    "System.Decimal")
Require-Method "MegaCrit.Sts2.Core.Commands.PlayerCmd" "LoseGold" @(
    "System.Decimal", "MegaCrit.Sts2.Core.Entities.Players.Player",
    "MegaCrit.Sts2.Core.Entities.Gold.GoldLossType")
Require-Method "MegaCrit.Sts2.Core.Commands.PlayerCmd" "GainGold" @(
    "System.Decimal", "MegaCrit.Sts2.Core.Entities.Players.Player", "System.Boolean")
Require-Method "MegaCrit.Sts2.Core.Commands.CardPileCmd" "RemoveFromDeck" @(
    "MegaCrit.Sts2.Core.Models.CardModel", "System.Boolean")
Require-Method "MegaCrit.Sts2.Core.Commands.CardPileCmd" "RemoveFromDeck" @(
    'System.Collections.Generic.IReadOnlyList`1[[MegaCrit.Sts2.Core.Models.CardModel, sts2, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null]]', "System.Boolean")
Require-Method "MegaCrit.Sts2.Core.Entities.Players.Player" "FromSerializable" @(
    "MegaCrit.Sts2.Core.Saves.Runs.SerializablePlayer")
Require-Method "MegaCrit.Sts2.Core.Entities.Players.Player" "SyncWithSerializedPlayer" @(
    "MegaCrit.Sts2.Core.Saves.Runs.SerializablePlayer")
Require-Method "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantInventory" "Initialize" @(
    "MegaCrit.Sts2.Core.Entities.Merchant.MerchantInventory", "MegaCrit.Sts2.Core.Entities.Merchant.MerchantDialogueSet")
Require-Method "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantInventory" "UpdateNavigation" @()
Require-Method "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantInventory" "DoOpenAnimation" @()
Require-Method "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantInventory" "OnPurchaseCompleted" @(
    "MegaCrit.Sts2.Core.Entities.Merchant.PurchaseStatus", "MegaCrit.Sts2.Core.Entities.Merchant.MerchantEntry")
Require-Field "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantCardRemoval" "_removalVisual" "Godot.Sprite2D"
Require-Method "MegaCrit.Sts2.Core.Nodes.Screens.Shops.NMerchantDialogue" "ShowRandom" @(
    'System.Collections.Generic.IEnumerable`1[[MegaCrit.Sts2.Core.Localization.LocString, sts2, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null]]')
Require-Method "MegaCrit.Sts2.Core.Nodes.Multiplayer.NGenericPopup" "Create" @()
Require-Method "MegaCrit.Sts2.Core.Nodes.CommonUi.NPopupYesNoButton" "SetText" @("System.String")
Require-Method "MegaCrit.Sts2.Core.Nodes.CommonUi.NPopupYesNoButton" "DisconnectHotkeys" @()
Require-Method "MegaCrit.Sts2.Core.Nodes.GodotExtensions.NClickableControl" "SetEnabled" @("System.Boolean")
Require-Method "MegaCrit.sts2.Core.Nodes.TopBar.NTopBarGold" "Initialize" @(
    "MegaCrit.Sts2.Core.Entities.Players.Player")
Require-Field "MegaCrit.sts2.Core.Nodes.TopBar.NTopBarGold" "_goldLabel" "MegaCrit.Sts2.addons.mega_text.MegaLabel"
Require-Method "MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet" "CreateAndShow" @(
    "Godot.Control", "MegaCrit.Sts2.Core.HoverTips.IHoverTip", "MegaCrit.Sts2.Core.HoverTips.HoverTipAlignment")
Require-Method "MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet" "Remove" @("Godot.Control")

$cardRarity = Require-Type "MegaCrit.Sts2.Core.Entities.Cards.CardRarity"
$cardNames = [Enum]::GetNames($cardRarity)
if ($cardNames -contains "Gold") { throw "CardRarity unexpectedly contains Gold; revisit black-market classification." }
if ($cardNames -notcontains "Rare") { throw "CardRarity.Rare is missing." }

$relicRarity = Require-Type "MegaCrit.Sts2.Core.Entities.Relics.RelicRarity"
if ([Enum]::GetNames($relicRarity) -notcontains "Rare") { throw "RelicRarity.Rare is missing." }

$manifest = Get-Content (Join-Path $PSScriptRoot "..\SpireEconomy.json") -Raw | ConvertFrom-Json
$supportedLanguages = @("deu", "eng", "esp", "fra", "ind", "ita", "jpn", "kor",
    "pol", "ptb", "rus", "spa", "tha", "tur", "zhs", "zht")
$localizationRoot = Join-Path $PSScriptRoot "..\SpireEconomy\localization"
foreach ($language in $supportedLanguages) {
    foreach ($table in @("cards.json", "gameplay_ui.json", "settings_ui.json")) {
        $localizationPath = Join-Path $localizationRoot "$language\$table"
        if (-not (Test-Path -LiteralPath $localizationPath)) {
            throw "Missing localization table: $localizationPath"
        }
        Get-Content -LiteralPath $localizationPath -Raw | ConvertFrom-Json | Out-Null
    }
}
$project = [xml](Get-Content (Join-Path $PSScriptRoot "..\SpireEconomy.csproj") -Raw)
$directoryBuild = [xml](Get-Content (Join-Path $PSScriptRoot "..\Directory.Build.props") -Raw)

$baseLibPackage = $project.Project.ItemGroup.PackageReference |
    Where-Object { $_.Include -eq "Alchyr.Sts2.BaseLib" }
if ($baseLibPackage.Version -ne "3.4.5") { throw "Project must compile against BaseLib 3.4.5." }

$baseLibDependency = $manifest.dependencies | Where-Object { $_.id -eq "BaseLib" }
if ($baseLibDependency.min_version -ne "3.4.5") { throw "Manifest must require BaseLib 3.4.5." }

$godotPath = [string]$directoryBuild.Project.PropertyGroup.GodotPath
if ([string]::IsNullOrWhiteSpace($godotPath) -or -not (Test-Path -LiteralPath $godotPath)) {
    throw "Directory.Build.props does not point to an existing Godot executable."
}

$releaseInfoPath = Join-Path $GamePath "release_info.json"
$releaseInfo = Get-Content -LiteralPath $releaseInfoPath -Raw | ConvertFrom-Json
if ($releaseInfo.version -ne "v0.115.0") {
    throw "Compatibility audit targets STS2 v0.115.0, installed version is $($releaseInfo.version)."
}

$patchSource = Get-ChildItem (Join-Path $PSScriptRoot "..\SpireEconomyCode\Patches") -Filter "*.cs" |
    ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }
if (($patchSource -join "`n") -match "HarmonyPatch\s*\(\s*typeof\s*\(\s*PlayerCmd\s*\)") {
    throw "Global PlayerCmd patch detected; vanilla gold changes must remain isolated from Debt."
}
if (($patchSource -join "`n") -match "HasRelic\s*\([^)]*LordsParasol|typeof\s*\(\s*LordsParasol") {
    throw "Relic-specific Lord's Parasol compatibility hack detected; use transaction context instead."
}

Write-Output "Static API and project-file checks passed for sts2.dll v0.115.0 targets."
