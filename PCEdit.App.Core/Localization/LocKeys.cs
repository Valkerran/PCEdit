namespace PCEdit.App.Core.Localization;

/// <summary>
/// String-catalog keys referenced from C# (ViewModels, services, converters). XAML uses the
/// key literally via the head's <c>Translate</c> markup extension. A unit test asserts every
/// value here exists in <c>Strings.resx</c>.
/// </summary>
public static class LocKeys
{
    public const string Common_Cancel = "Common_Cancel";
    public const string Common_Discard = "Common_Discard";
    public const string Common_Ok = "Common_Ok";
    public const string Common_CloseWithoutSaving = "Common_CloseWithoutSaving";
    public const string Common_KeepEditing = "Common_KeepEditing";

    public const string Quit_DiscardTitle = "Quit_DiscardTitle";
    public const string Quit_DiscardBody = "Quit_DiscardBody";

    public const string Shell_Title = "Shell_Title";
    public const string Shell_PageLoadFailed = "Shell_PageLoadFailed";
    public const string Error_UnexpectedTitle = "Error_UnexpectedTitle";
    public const string Error_UnexpectedBody = "Error_UnexpectedBody";
    public const string Settings_WriteFailedTitle = "Settings_WriteFailedTitle";
    public const string Settings_WriteFailed = "Settings_WriteFailed";
    public const string Nav_OpenFile = "Nav_OpenFile";
    public const string Nav_Overview = "Nav_Overview";
    public const string Nav_Inventories = "Nav_Inventories";
    public const string Nav_TerraTokens = "Nav_TerraTokens";
    public const string Nav_Teleport = "Nav_Teleport";
    public const string Nav_About = "Nav_About";

    public const string Announce_ErrorPrefix = "Announce_ErrorPrefix";

    public const string Dirty_Unsaved = "Dirty_Unsaved";
    public const string Dirty_Saved = "Dirty_Saved";

    public const string Save_Ok = "Save_Ok";
    public const string Save_OkAnnounce = "Save_OkAnnounce";
    public const string Save_OkNoBackup = "Save_OkNoBackup";
    public const string Save_Failed = "Save_Failed";
    public const string Save_FailedNoPermission = "Save_FailedNoPermission";
    public const string Save_ChangedOnDisk = "Save_ChangedOnDisk";
    public const string Save_ChangedTitle = "Save_ChangedTitle";
    public const string Save_ChangedBody = "Save_ChangedBody";
    public const string Save_ChangedOverwrite = "Save_ChangedOverwrite";

    public const string OpenFile_DiscardTitle = "OpenFile_DiscardTitle";
    public const string OpenFile_DiscardBody = "OpenFile_DiscardBody";
    public const string OpenFile_PickerTitle = "OpenFile_PickerTitle";
    public const string OpenFile_LoadingAnnounce = "OpenFile_LoadingAnnounce";
    public const string OpenFile_Loaded = "OpenFile_Loaded";
    public const string OpenFile_LoadFailed = "OpenFile_LoadFailed";
    public const string FilePicker_NotLocal = "FilePicker_NotLocal";
    public const string OpenFile_LoadFailedDetail = "OpenFile_LoadFailedDetail";

    public const string Overview_PlayerLocation = "Overview_PlayerLocation";
    public const string Overview_PlayerProgress = "Overview_PlayerProgress";
    public const string Overview_GameVersion = "Overview_GameVersion";
    public const string Overview_AttentionOverCapacity = "Overview_AttentionOverCapacity";
    public const string Overview_AttentionNearLoadLimit = "Overview_AttentionNearLoadLimit";
    public const string Repair_Preview = "Repair_Preview";
    public const string Repair_Nothing = "Repair_Nothing";
    public const string Repair_TypeCount = "Repair_TypeCount";
    public const string Repair_SaveTitle = "Repair_SaveTitle";
    public const string Repair_Done = "Repair_Done";
    public const string Repair_Failed = "Repair_Failed";
    public const string Repair_FailedTitle = "Repair_FailedTitle";
    public const string Repair_FailedClosed = "Repair_FailedClosed";
    public const string Repair_FreeSlots = "Repair_FreeSlots";
    public const string Repair_PreviewMoved = "Repair_PreviewMoved";
    public const string Repair_DoneMoved = "Repair_DoneMoved";

    public const string Vital_Ok = "Vital_Ok";
    public const string Vital_Low = "Vital_Low";
    public const string Vital_Critical = "Vital_Critical";

    public const string Terraform_HintCollapsed = "Terraform_HintCollapsed";
    public const string Terraform_HintExpanded = "Terraform_HintExpanded";
    public const string Terraform_InvalidLevels = "Terraform_InvalidLevels";
    public const string Terraform_InvalidPurification = "Terraform_InvalidPurification";
    public const string Terraform_InvalidMagneticStabilization = "Terraform_InvalidMagneticStabilization";
    public const string Terraform_Updated = "Terraform_Updated";

    public const string Inventories_MoveA11y = "Inventories_MoveA11y";
    public const string Inventories_WorldAll = "Inventories_WorldAll";
    public const string Inventories_WorldUnknown = "Inventories_WorldUnknown";

    public const string Inv_PlayerInventory = "Inv_PlayerInventory";
    public const string Inv_PlayerEquipment = "Inv_PlayerEquipment";
    public const string Inv_Container = "Inv_Container";
    public const string Inv_Fallback = "Inv_Fallback";
    public const string Inv_NotInInventory = "Inv_NotInInventory";
    public const string Inv_AlreadyThere = "Inv_AlreadyThere";
    public const string Inv_DestNotFound = "Inv_DestNotFound";
    public const string Inv_DestFull = "Inv_DestFull";
    public const string Inv_DestNoRoom = "Inv_DestNoRoom";
    public const string SelectInv_MovedMany = "SelectInv_MovedMany";

    public const string SelectInv_MoveIncomplete = "SelectInv_MoveIncomplete";
    public const string SelectInv_Moved = "SelectInv_Moved";
    public const string SelectInv_NoMatch = "SelectInv_NoMatch";
    public const string SelectInv_OptionA11y = "SelectInv_OptionA11y";
    public const string SelectInv_OptionNoRoomA11y = "SelectInv_OptionNoRoomA11y";
    public const string SelectInv_OptionTagA11y = "SelectInv_OptionTagA11y";
    public const string Inventories_OriginBuilt = "Inventories_OriginBuilt";
    public const string Inventories_OriginMap = "Inventories_OriginMap";
    public const string Inventories_OriginWreck = "Inventories_OriginWreck";

    public const string Inventories_LogisticsSummary = "Inventories_LogisticsSummary";
    public const string Logistics_Everything = "Logistics_Everything";
    public const string Logistics_PriorityUnknown = "Logistics_PriorityUnknown";
    public const string Logistics_Applied = "Logistics_Applied";

    public const string TerraTokens_ChoosePlayer = "TerraTokens_ChoosePlayer";
    public const string TerraTokens_InvalidAmount = "TerraTokens_InvalidAmount";
    public const string TerraTokens_Granted = "TerraTokens_Granted";

    public const string Teleport_PositionFromLandmark = "Teleport_PositionFromLandmark";
    public const string Teleport_PositionReset = "Teleport_PositionReset";
    public const string Teleport_PositionUnreadable = "Teleport_PositionUnreadable";
    public const string Teleport_ChoosePlayer = "Teleport_ChoosePlayer";
    public const string Teleport_ChoosePlanet = "Teleport_ChoosePlanet";
    public const string Teleport_InvalidCoords = "Teleport_InvalidCoords";
    public const string Teleport_Done = "Teleport_Done";
    public const string Teleport_OtherPlanet = "Teleport_OtherPlanet";
    public const string Teleport_LandmarkPlanetHash = "Teleport_LandmarkPlanetHash";
    public const string Teleport_LandmarkNoPlanetHash = "Teleport_LandmarkNoPlanetHash";
    public const string Teleport_LandmarkAllWorlds = "Teleport_LandmarkAllWorlds";
    public const string Teleport_AimedAtWorld = "Teleport_AimedAtWorld";

    public const string About_Version = "About_Version";

    public const string Disclaimer_Title = "Disclaimer_Title";
    public const string Disclaimer_Body = "Disclaimer_Body";
    public const string Disclaimer_Acknowledge = "Disclaimer_Acknowledge";
}
