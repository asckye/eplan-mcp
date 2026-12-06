namespace EplanMcp.Contracts;

/// <summary>
/// Names of Bridge operations carried by <c>invoke</c>, formatted <c>&lt;resource&gt;.&lt;action&gt;</c>.
/// New capabilities add operations here, not new JSON-RPC methods (ADR-0003).
/// </summary>
public static class OperationNames
{
    public const string MacroStore = "macro.store";
    public const string PlacementDeletePlan = "placement.delete.plan";
    public const string PlacementDeleteExecute = "placement.delete.execute";
    public const string UnplacedDeletePlan = "function.unplaced.delete.plan";
    public const string UnplacedDeleteExecute = "function.unplaced.delete.execute";
    /// <summary>What eplan_potential_update would change on potential definitions. Reads only.</summary>
    public const string PotentialUpdatePlan = "potential.update.plan";
    /// <summary>Writes potential definition properties in one checked transaction (docs/tools/eplan_potential_update.md).</summary>
    public const string PotentialUpdateExecute = "potential.update.execute";
    /// <summary>Read current UI context and a bounded selection block.</summary>
    public const string SelectionGet = "selection.get";
    /// <summary>Set UI selection without a project transaction.</summary>
    public const string SelectionSet = "selection.set";
    /// <summary>Same-page placement editing preview.</summary>
    public const string PlacementEditPlan = "placement.edit.plan";
    /// <summary>Approved placement editing with readback and one undo step.</summary>
    public const string PlacementEditExecute = "placement.edit.execute";
    /// <summary>Read-only page graphic edit planning.</summary>
    public const string GraphicEditPlan = "graphic.edit.plan";
    /// <summary>Approved page graphic editing in one undo transaction.</summary>
    public const string GraphicEditExecute = "graphic.edit.execute";
    /// <summary>Read-only layout preflight for primitive creation.</summary>
    public const string PlacementTextCreatePlan = "placement.text.create.plan";
    /// <summary>Read-only page issues and detached target comparison evidence.</summary>
    public const string PageReview = "page.review";
    /// <summary>Plans one unverified catalog group without invoking it.</summary>
    public const string ApiTryPlan = "api.try.plan";
    /// <summary>Executes one generated catalog call with outcome tracking.</summary>
    public const string ApiTryExecute = "api.try.execute";
    public const string ActionTryPlan = "action.try.plan";
    public const string ActionTryExecute = "action.try.execute";
    /// <summary>Finds exact dictionary object identities in an open project; never writes.</summary>
    public const string ObjectFind = "object.find";
    /// <summary>Reads a bounded property block of an exact, digest-checked dictionary object.</summary>
    public const string ObjectGet = "object.get";
    /// <summary>Complete-page connection creation preview; JSON arguments, WritePlan result.</summary>
    public const string ConnectionCreatePlan = "connection.create.plan";
    /// <summary>Two-commit connection creation; approved request/fingerprint, JSON result.</summary>
    public const string ConnectionCreateExecute = "connection.create.execute";
    /// <summary>Unified primitive creation, retaining the staged operation name. Arguments: <see cref="PlacementTextCreateArgs"/>; data: <see cref="PlacementTextCreateData"/>.</summary>
    public const string PlacementTextCreateExecute = "placement.text.create.execute";

    /// <summary>Unregistered reference-copy preparation; arguments: ReferencePrepareArgs; data: ReferenceCopyData.</summary>
    public const string ReferencePrepare = "reference.prepare";
    /// <summary>Unregistered owned-copy close; arguments: ReferenceCloseArgs; data: ProjectListData.</summary>
    public const string ReferenceClose = "reference.close";
    /// <summary>B1 planning without a Host tool. Arguments: PropertySetArgs; data: PropertySetPlan.</summary>
    public const string PropertySetPlan = "property.set.plan";

    /// <summary>B1 transaction executor without a Host tool. Arguments: PropertySetArgs; data: PropertySetData.</summary>
    public const string PropertySetExecute = "property.set.execute";

    /// <summary>Read-only resolved project/page property block. Arguments: PropertyReadArgs; data: PropertyReadData.</summary>
    public const string PropertyRead = "property.read";

    /// <summary>One guarded typed plan step with one write outcome. Arguments: PlanStepExecuteArgs.</summary>
    public const string PlanStepExecute = "plan.step.execute";

    /// <summary>Read-only, complete step precondition check in one main-thread call.</summary>
    public const string PlanStepGuard = "plan.step.guard";

    /// <summary>Read-only complete macro prediction input. Arguments: PlanMacroInspectArgs; data: PlanMacroInspectData.</summary>
    public const string PlanMacroInspect = "plan.macro.inspect";

    /// <summary>Read-only whitelist preview. Arguments: ActionRunArgs; data: WritePlan.</summary>
    public const string ActionRunPlan = "action.plan";
    /// <summary>Export-only whitelist execution. Arguments: ActionRunArgs; data: ActionRunData.</summary>
    public const string ActionRun = "action.run";
    /// <summary>Write-only whitelist execution with outcome recovery. Arguments: ActionRunArgs; data: ActionRunData.</summary>
    public const string ActionRunExecute = "action.execute";
    /// <summary>Lists the projects open in EPLAN. Arguments: <see cref="ProjectListArgs"/>; data: <see cref="ProjectListData"/>.</summary>
    public const string ProjectList = "project.list";

    /// <summary>Overview of one project: counts, pages per type, optionally its properties. Arguments: <see cref="ProjectGetArgs"/>; data: <see cref="ProjectGetData"/>.</summary>
    public const string ProjectGet = "project.get";

    /// <summary>Standalone Snapshot backup. Arguments: <see cref="ProjectBackupArgs"/>; data: <see cref="ProjectBackupData"/>.</summary>
    public const string ProjectBackup = "project.backup";

    /// <summary>Pages of one project, filtered and paged in the Bridge. Arguments: <see cref="PageListArgs"/>; data: <see cref="ListData{TItem}"/> of <see cref="PageSummary"/>.</summary>
    public const string PageList = "page.list";

    /// <summary>One page by its full name: type, description, devices, optionally its properties. Arguments: <see cref="PageGetArgs"/>; data: <see cref="PageGetData"/>.</summary>
    public const string PageGet = "page.get";

    /// <summary>Open or focus an exact page editor. Arguments: <see cref="PageOpenArgs"/>; data: <see cref="PageOpenData"/>.</summary>
    public const string PageOpen = "page.open";

    /// <summary>Read-only drawing discovery for an exact page. Arguments: <see cref="PageGetArgs"/>; data: <see cref="PageDrawingGeometry"/>.</summary>
    public const string PageDrawingGet = "page.drawing.get";

    /// <summary>
    /// Lists the devices of a project, filtered and sliced in the Bridge. Arguments: <see cref="DeviceListArgs"/>;
    /// data: <see cref="ListData{TItem}"/> of <see cref="DeviceListItem"/>.
    /// </summary>
    public const string DeviceList = "device.list";

    /// <summary>One device by tag. Arguments: <see cref="DeviceGetArgs"/>; data: <see cref="DeviceGetData"/>.</summary>
    public const string DeviceGet = "device.get";

    /// <summary>
    /// Lists the connections of a device, of a page, or of both, sliced in the Bridge. Arguments:
    /// <see cref="ConnectionListArgs"/>; data: <see cref="ListData{TItem}"/> of <see cref="ConnectionListItem"/>.
    /// </summary>
    public const string ConnectionList = "connection.list";

    /// <summary>
    /// Follows a circuit from one device across wires, same-name interruption points, terminals and (by mode) contacts
    /// or poles (ADR-0069). Arguments: <see cref="CircuitTraceArgs"/>; data: <see cref="CircuitTraceData"/>.
    /// </summary>
    public const string CircuitTrace = "circuit.trace";

    /// <summary>One cable by tag: type, ends, parts, and its cores sliced in the Bridge. Arguments: <see cref="CableGetArgs"/>; data: <see cref="CableGetData"/>.</summary>
    public const string CableGet = "cable.get";

    /// <summary>The terminal strips of a project with their counts, filtered, sorted and sliced in the Bridge. Arguments: <see cref="TerminalStripListArgs"/>; data: <see cref="ListData{TItem}"/> of <see cref="TerminalStripListItem"/>.</summary>
    public const string TerminalStripList = "terminal.strip.list";

    /// <summary>One terminal strip by name: its terminals in strip order, sliced in the Bridge, with their connections and bridges. Arguments: <see cref="TerminalStripGetArgs"/>; data: <see cref="TerminalStripGetData"/>.</summary>
    public const string TerminalStripGet = "terminal.strip.get";

    /// <summary>The 3D mounting layout (docs/tools/eplan_layout_get.md): installation spaces, enclosures with their mounting panel and door, placed objects, and devices with a part but no 3D placement yet. Arguments: <see cref="LayoutGetArgs"/>; data: <see cref="LayoutGetData"/>.</summary>
    public const string LayoutGet = "layout.get";

    /// <summary>Plans placing an enclosure by part in an installation space (docs/tools/eplan_enclosure_place.md). Arguments: <see cref="LayoutEnclosurePlaceArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string LayoutEnclosurePlacePlan = "layout.enclosure.place.plan";

    /// <summary>Places the planned enclosure in one transaction and reads it back (A136: Cabinet.Create, then SetParent to the space). Arguments: <see cref="LayoutEnclosurePlaceArgs"/>; data: <see cref="LayoutEnclosurePlaceData"/>.</summary>
    public const string LayoutEnclosurePlaceExecute = "layout.enclosure.place.execute";

    /// <summary>Plans routing the 3D connections of one installation space (docs/tools/eplan_connection_route.md); reads only. Arguments: <see cref="ConnectionRouteArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string ConnectionRoutePlan = "connection.route.plan";

    /// <summary>Routes the planned 3D connections in one transaction and reads their routes back (api-notes A141). Arguments: <see cref="ConnectionRouteArgs"/>; data: <see cref="ConnectionRouteData"/>.</summary>
    public const string ConnectionRouteExecute = "connection.route.execute";

    /// <summary>Plans placing rails, ducts and devices on an enclosure's mounting panel or door (docs/tools/eplan_layout_place.md). Arguments: <see cref="LayoutPlaceArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string LayoutPlacePlan = "layout.place.plan";

    /// <summary>Places the planned items in one transaction, in order, and reads them back (A136). Arguments: <see cref="LayoutPlaceArgs"/>; data: <see cref="LayoutPlaceData"/>.</summary>
    public const string LayoutPlaceExecute = "layout.place.execute";

    /// <summary>Plans inserting a model view of an installation space, its mounting panel or its door on a page (docs/tools/eplan_modelview_create.md). Arguments: <see cref="ModelViewCreateArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string ModelViewCreatePlan = "modelview.create.plan";

    /// <summary>Inserts the planned model view with InsertModelViewAction in one transaction and reads it back (A136). Arguments: <see cref="ModelViewCreateArgs"/>; data: <see cref="ModelViewCreateData"/>.</summary>
    public const string ModelViewCreateExecute = "modelview.create.execute";

    /// <summary>Plans removing rails, ducts and device placements from the 3D layout (docs/tools/eplan_layout_remove.md). Arguments: <see cref="LayoutRemoveArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string LayoutRemovePlan = "layout.remove.plan";

    /// <summary>Removes the planned layout objects in one transaction and reads back that they are gone. Arguments: <see cref="LayoutRemoveArgs"/>; data: <see cref="LayoutRemoveData"/>.</summary>
    public const string LayoutRemoveExecute = "layout.remove.execute";

    /// <summary>One PLC box by tag: station, rack, slot, and its channels with addresses and connections, sliced in the Bridge. Arguments: <see cref="PlcGetArgs"/>; data: <see cref="PlcGetData"/>.</summary>
    public const string PlcGet = "plc.get";

    /// <summary>
    /// Lists the parts a project uses, summed up per part number and variant, filtered and sliced in the Bridge.
    /// Arguments: <see cref="PartListArgs"/>; data: <see cref="ListData{TItem}"/> of <see cref="PartListItem"/>.
    /// </summary>
    public const string PartList = "part.list";

    /// <summary>
    /// Searches the parts database EPLAN is configured with, opened and closed again in the call, never changed:
    /// filtered, sorted and sliced in the Bridge. Arguments: <see cref="PartSearchArgs"/>; data: <see cref="PartSearchData"/>.
    /// </summary>
    public const string PartSearch = "part.search";

    /// <summary>
    /// Searches the keywords of the translation database EPLAN is configured with, opened read-only and closed again in
    /// the call, never changed. Arguments: <see cref="TranslationKeywordArgs"/>; data: <see cref="TranslationKeywordData"/>.
    /// </summary>
    public const string TranslationKeywordSearch = "translation.keyword.search";

    /// <summary>
    /// A project's revision state by its link file's extension, its revision log sliced in the Bridge, and the pages
    /// EPLAN lists as changed; never changes a revision. Arguments: <see cref="RevisionListArgs"/>; data:
    /// <see cref="RevisionListData"/>.
    /// </summary>
    public const string RevisionList = "revision.list";

    /// <summary>Read project symbol libraries and variant geometry.</summary>
    public const string SymbolSearch = "symbol.search";

    /// <summary>
    /// The placeholder objects of a project, or of one page, with their value sets, variables, values and current
    /// values, sorted and sliced in the Bridge; never applies a value set. Arguments: <see cref="PlaceholderListArgs"/>;
    /// data: <see cref="PlaceholderListData"/>.
    /// </summary>
    public const string PlaceholderList = "placeholder.list";

    /// <summary>
    /// Plans applying a value set to one placeholder on a page: the change, the values it applies, the fingerprint.
    /// Reads only. Arguments: <see cref="PlaceholderApplyArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string PlaceholderApplyPlan = "placeholder.apply.plan";

    /// <summary>
    /// Applies the planned value set in one transaction and reads the placeholder back. Arguments:
    /// <see cref="PlaceholderApplyArgs"/> with the plan's fingerprint; data: <see cref="PlaceholderApplyData"/>.
    /// </summary>
    public const string PlaceholderApplyExecute = "placeholder.apply.execute";

    /// <summary>
    /// EPLAN's system messages of this session, newest first, filtered and sliced in the Bridge. Arguments:
    /// <see cref="MessageListArgs"/>; data: <see cref="MessageListData"/>.
    /// </summary>
    public const string MessageList = "message.list";

    /// <summary>
    /// The check messages stored in a project (the last check's results), filtered and sliced in the Bridge; never
    /// runs a check. Arguments: <see cref="CheckListArgs"/>; data: <see cref="CheckListData"/>.
    /// </summary>
    public const string CheckList = "check.list";

    /// <summary>
    /// The window macros below EPLAN's macro directory, filtered by path and sliced in the Bridge; never opens a macro.
    /// Arguments: <see cref="MacroListArgs"/>; data: <see cref="MacroListData"/>.
    /// </summary>
    public const string MacroList = "macro.list";

    /// <summary>
    /// One window macro below the macro directory, opened in a project without inserting it: representations, variants,
    /// size and functions. Arguments: <see cref="MacroGetArgs"/>; data: <see cref="MacroGetData"/>.
    /// </summary>
    public const string MacroGet = "macro.get";

    /// <summary>
    /// The plan of eplan_page_create: checks the names and that they are free, never writes. Arguments:
    /// <see cref="PageCreateArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string PageCreatePlan = "page.create.plan";

    /// <summary>
    /// Creates the planned pages in one transaction, after checking the plan's fingerprint. Arguments:
    /// <see cref="PageCreateArgs"/> with the fingerprint; data: <see cref="PageCreateData"/>.
    /// </summary>
    public const string PageCreateExecute = "page.create.execute";

    /// <summary>
    /// The plan of eplan_page_update: finds the pages and lists the descriptions that change, never writes. Arguments:
    /// <see cref="PageUpdateArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string PageUpdatePlan = "page.update.plan";

    /// <summary>Independent page identity, raw 11016 and effective frame readback; ProjectSnapshotArgs to a page/state dictionary.</summary>
    public const string PagePlotFrameInspect = "page.plotframe.inspect";

    /// <summary>Plans literal page free-text replacements. Arguments: <see cref="PageTextReplaceArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string PageTextReplacePlan = "page.text.replace.plan";

    /// <summary>Executes <see cref="PageTextReplaceArgs"/> after checking its fingerprint; data: <see cref="PageTextReplaceData"/>.</summary>
    public const string PageTextReplaceExecute = "page.text.replace.execute";

    /// <summary>Read-only text evidence: <see cref="ProjectSnapshotArgs"/> with explicit pages to a list of <see cref="PageTextInspection"/>.</summary>
    public const string PageTextInspect = "page.text.inspect";

    /// <summary>
    /// Changes the planned descriptions in one language in one transaction, keeping the other languages. Arguments:
    /// <see cref="PageUpdateArgs"/> with the fingerprint; data: <see cref="PageUpdateData"/>.
    /// </summary>
    public const string PageUpdateExecute = "page.update.execute";

    /// <summary>
    /// The plan of eplan_device_update: finds the device and the functions to rename, checks the new tag is free, never
    /// writes. Arguments: <see cref="DeviceUpdateArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string DeviceUpdatePlan = "device.update.plan";

    /// <summary>
    /// Renames the device's main and auxiliary functions in one transaction. Arguments: <see cref="DeviceUpdateArgs"/>
    /// with the fingerprint; data: <see cref="DeviceUpdateData"/>.
    /// </summary>
    public const string DeviceUpdateExecute = "device.update.execute";

    /// <summary>
    /// The plan of eplan_device_place: checks the page, the point, the part and its variant in the parts database, and
    /// that the tag is free, never writes. Arguments: <see cref="DevicePlaceArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string DevicePlacePlan = "device.place.plan";

    /// <summary>
    /// Places the part's device on the page and gives all its functions the tag, in one transaction, then reads back.
    /// Arguments: <see cref="DevicePlaceArgs"/> with the fingerprint; data: <see cref="DevicePlaceData"/>.
    /// </summary>
    public const string DevicePlaceExecute = "device.place.execute";

    /// <summary>
    /// The plan of eplan_connection_generate: finds the pages and counts their connections, never writes. Arguments:
    /// <see cref="ConnectionGenerateArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string ConnectionGeneratePlan = "connection.generate.plan";

    /// <summary>
    /// Generates connections on the planned pages in one transaction, updating only. Arguments:
    /// <see cref="ConnectionGenerateArgs"/> with the fingerprint; data: <see cref="ConnectionGenerateData"/>.
    /// </summary>
    public const string ConnectionGenerateExecute = "connection.generate.execute";

    /// <summary>
    /// The plan of eplan_macro_insert: checks the page, the macro's path and content and where its outline goes, never
    /// writes. Arguments: <see cref="MacroInsertArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string MacroInsertPlan = "macro.insert.plan";

    /// <summary>
    /// Inserts the window macro on the page in one transaction and reads the inserted devices back. Arguments:
    /// <see cref="MacroInsertArgs"/> with the fingerprint; data: <see cref="MacroInsertData"/>.
    /// </summary>
    public const string MacroInsertExecute = "macro.insert.execute";

    /// <summary>
    /// The plan of eplan_plc_rack: checks the cards, lays the pictures side by side and checks every insertion. Arguments:
    /// <see cref="PlcRackArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string PlcRackPlan = "plc.rack.plan";

    /// <summary>
    /// Draws a PLC rack in one transaction: overviews, renames, parts, then the pictures joined to the cards. Arguments:
    /// <see cref="PlcRackArgs"/> with the fingerprint; data: <see cref="PlcRackData"/>.
    /// </summary>
    public const string PlcRackExecute = "plc.rack.execute";

    /// <summary>
    /// The plan of eplan_circuit_create (ADR-0071): lays out the circuit block and checks every placement. Arguments:
    /// <see cref="CircuitCreateArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string CircuitCreatePlan = "circuit.create.plan";

    /// <summary>
    /// Draws a circuit block in one undo step: placements, autoconnect breaks, then one generation. Arguments:
    /// <see cref="CircuitCreateArgs"/> with the fingerprint; data: <see cref="CircuitCreateData"/>.
    /// </summary>
    public const string CircuitCreateExecute = "circuit.create.execute";

    /// <summary>
    /// The plan of eplan_import_dxf: finds the page and reads the file the Host resolved below its import root again,
    /// never writes. Arguments: <see cref="ImportDxfArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string ImportDxfPlan = "import.dxf.plan";

    /// <summary>
    /// Imports the drawing onto the page in one transaction and counts the objects it added. Arguments:
    /// <see cref="ImportDxfArgs"/> with the fingerprint; data: <see cref="ImportDxfData"/>.
    /// </summary>
    public const string ImportDxfExecute = "import.dxf.execute";

    /// <summary>Validates a PDF and counts existing comments. Arguments: ImportPdfCommentsArgs; data: WritePlan.</summary>
    public const string ImportPdfCommentsPlan = "import.pdf_comments.plan";

    /// <summary>Imports sticky notes in one undo step, or rolls back a no-op. Data: ImportPdfCommentsData.</summary>
    public const string ImportPdfCommentsExecute = "import.pdf_comments.execute";

    /// <summary>Read-only project list import plan. Arguments: <see cref="ImportListArgs"/>; data: <see cref="WritePlan"/> with counts and converter details.</summary>
    public const string ImportListPlan = "import.list.plan";

    /// <summary>Backs up and imports a project list in one transaction. Arguments: <see cref="ImportListArgs"/>; data: <see cref="ImportListData"/>.</summary>
    public const string ImportListExecute = "import.list.execute";

    /// <summary>Read-only PLC import plan; arguments: <see cref="ImportPlcArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string ImportPlcPlan = "import.plc.plan";

    /// <summary>Backs up and imports with transaction checks; arguments: <see cref="ImportPlcArgs"/>; data: <see cref="ImportPlcData"/>.</summary>
    public const string ImportPlcExecute = "import.plc.execute";

    /// <summary>
    /// The plan of eplan_import_pxf: checks the EPJ file the Host resolved below its import root and that the scratch
    /// folder has no project of the name, never writes; no open project is involved. Arguments: <see cref="ImportPxfArgs"/>;
    /// data: <see cref="WritePlan"/> whose project path is the new project's.
    /// </summary>
    public const string ImportPxfPlan = "import.pxf.plan";

    /// <summary>
    /// Lets EPLAN import the EPJ file as a new project at the planned path, without opening it, and checks its files; on
    /// any failure deletes the files the import made. Arguments: <see cref="ImportPxfArgs"/> with the fingerprint; data:
    /// <see cref="ImportPxfData"/>.
    /// </summary>
    public const string ImportPxfExecute = "import.pxf.execute";

    /// <summary>
    /// The plan of eplan_check_run: finds the pages and counts the project's check messages, never checks. Arguments:
    /// <see cref="CheckRunArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string CheckRunPlan = "check.run.plan";

    /// <summary>
    /// Runs EPLAN's check on the planned pages or the whole project in one transaction, which replaces the project's
    /// check messages, and reads them back. Arguments: <see cref="CheckRunArgs"/> with the fingerprint; data:
    /// <see cref="CheckRunData"/>.
    /// </summary>
    public const string CheckRunExecute = "check.run.execute";

    /// <summary>
    /// The plan of eplan_report_update: finds the report pages to update, or counts all of them, never updates.
    /// Arguments: <see cref="ReportUpdateArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string ReportUpdatePlan = "report.update.plan";

    /// <summary>Plans report page generation.</summary>
    public const string ReportCreatePlan = "report.create.plan";
    /// <summary>Creates report pages.</summary>
    public const string ReportCreateExecute = "report.create.execute";

    /// <summary>
    /// Updates all reports of the project, or the planned report pages one by one, in one transaction, and compares the
    /// report pages before and after. Arguments: <see cref="ReportUpdateArgs"/> with the fingerprint; data:
    /// <see cref="ReportUpdateData"/>.
    /// </summary>
    public const string ReportUpdateExecute = "report.update.execute";

    /// <summary>
    /// The plan of eplan_export_pdf: finds the project and the pages (all when none are given) and checks the scheme,
    /// never exports. Arguments: <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/>.
    /// </summary>
    public const string ExportPdfPlan = "export.pdf.plan";

    /// <summary>
    /// Exports the pages as one PDF file into the Host's new, empty folder, then sets EPLAN's last used scheme back if
    /// the export changed it. Arguments: <see cref="ExportArgs"/> with the folder and file name; data: <see cref="ExportRunData"/>.
    /// </summary>
    public const string ExportPdfRun = "export.pdf.run";

    /// <summary>The plan of eplan_export_dxf, as <see cref="ExportPdfPlan"/>. Arguments: <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/>.</summary>
    public const string ExportDxfPlan = "export.dxf.plan";

    /// <summary>
    /// Exports the pages as DXF or DWG files, one per page, into the Host's new folder; the scheme may add subfolders.
    /// Arguments: <see cref="ExportArgs"/> with the folder; data: <see cref="ExportRunData"/>.
    /// </summary>
    public const string ExportDxfRun = "export.dxf.run";

    /// <summary>The plan of eplan_export_image: finds the project and 1 to 20 pages. Arguments: <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/>.</summary>
    public const string ExportImagePlan = "export.image.plan";

    /// <summary>
    /// Exports each page as one image into the Host's new folder, reporting progress and stopping at a cancel before each
    /// page. Arguments: <see cref="ExportArgs"/> with the folder; data: <see cref="ExportRunData"/> with the page of each file.
    /// </summary>
    public const string ExportImageRun = "export.image.run";

    /// <summary>The plan of eplan_export_pxf: finds the project, never exports. Arguments: <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/>.</summary>
    public const string ExportPxfPlan = "export.pxf.plan";

    /// <summary>
    /// Exports the whole project, connections included, as one EPJ (PXF) file into the Host's new, empty folder; EPLAN
    /// adds the extension. Arguments: <see cref="ExportArgs"/> with the folder, the file name without extension and
    /// <see cref="ExportArgs.IncludeMasterData"/>; data: <see cref="ExportRunData"/>.
    /// </summary>
    public const string ExportPxfRun = "export.pxf.run";

    /// <summary>The plan of eplan_export_parts: finds the project, never exports. Arguments: <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/>.</summary>
    public const string ExportPartsPlan = "export.parts.plan";

    /// <summary>
    /// Exports the project's parts list as one XML file into the Host's new, empty folder. Arguments:
    /// <see cref="ExportArgs"/> with the folder and the file name, <c>.xml</c> included; data: <see cref="ExportRunData"/>.
    /// </summary>
    public const string ExportPartsRun = "export.parts.run";

    /// <summary>
    /// The plan of eplan_export_labels: finds the project, the labelling scheme and its output format, and checks the
    /// language, never exports. Arguments: <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/> with the extension.
    /// </summary>
    public const string ExportLabelsPlan = "export.labels.plan";

    /// <summary>
    /// Exports labels of the project with a labelling scheme as one file into the Host's new, empty folder. Arguments:
    /// <see cref="ExportArgs"/> with the folder and the file name, the plan's extension included; data: <see cref="ExportRunData"/>.
    /// </summary>
    public const string ExportLabelsRun = "export.labels.run";

    /// <summary>
    /// The plan of eplan_export_untranslated: finds the project and checks the languages are its translation languages,
    /// never exports. Arguments: <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/>.
    /// </summary>
    public const string ExportUntranslatedPlan = "export.untranslated.plan";

    /// <summary>
    /// Exports the project's texts that the translation database has no translation for, in the given languages, as one
    /// tab-separated text file into the Host's new, empty folder. Arguments: <see cref="ExportArgs"/> with the folder and
    /// the file name, <c>.txt</c> included; data: <see cref="ExportRunData"/> with the languages.
    /// </summary>
    public const string ExportUntranslatedRun = "export.untranslated.run";

    /// <summary>
    /// The plan of eplan_part_export: opens the configured parts database, checks the given part numbers are in it and
    /// closes it again, never exports. Arguments: <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/> with the database.
    /// </summary>
    public const string PartExportPlan = "part.export.plan";

    /// <summary>
    /// Exports the given parts, every variant of each, or every part of the configured parts database as one XML or EDZ
    /// file into the Host's new, empty folder. Arguments: <see cref="ExportArgs"/> with the folder and the file name, its
    /// extension included; data: <see cref="ExportRunData"/> with the database and the part count.
    /// </summary>
    public const string PartExportRun = "part.export.run";

    /// <summary>
    /// The plan of eplan_translation_export: names the configured translation database, never exports. Arguments:
    /// <see cref="ExportArgs"/>; data: <see cref="ExportPlanData"/> with the database.
    /// </summary>
    public const string TranslationExportPlan = "translation.export.plan";

    /// <summary>
    /// Exports the whole configured translation database as one tab-separated text or XML file into the Host's new, empty
    /// folder. Arguments: <see cref="ExportArgs"/> with the folder and the file name, its extension included; data:
    /// <see cref="ExportRunData"/> with the database.
    /// </summary>
    public const string TranslationExportRun = "translation.export.run";

    /// <summary>Validates the translation file and previews its first ten rows; args: TranslationImportArgs; data: WritePlan.</summary>
    public const string TranslationImportPlan = "translation.import.plan";

    /// <summary>Imports into the backed-up translation database; args: TranslationImportArgs; data: TranslationImportData.</summary>
    public const string TranslationImportExecute = "translation.import.execute";

    /// <summary>
    /// Previews adding keywords to, and filling missing translations of, the configured translation database, and
    /// classifies every requested translation as add, fill or keep against the database as it is now. Arguments:
    /// <see cref="TranslationKeywordSetArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string TranslationKeywordSetPlan = "translation.keyword.set.plan";

    /// <summary>
    /// Writes the planned keywords through the same merging import as
    /// <see cref="TranslationImportExecute"/>, so an existing translation is never overwritten (api-notes A47).
    /// Arguments: <see cref="TranslationKeywordSetArgs"/>; data: <see cref="TranslationKeywordSetData"/>.
    /// </summary>
    public const string TranslationKeywordSetExecute = "translation.keyword.set.execute";

    /// <summary>
    /// The plan of eplan_page_delete: finds the pages by their exact names and the devices their removal leaves without a
    /// main function, never writes. Arguments: <see cref="PageDeleteArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string PageDeletePlan = "page.delete.plan";

    /// <summary>
    /// Backs the project up, then removes the planned pages in one transaction and reads back (ADR-0013). Arguments:
    /// <see cref="PageDeleteArgs"/> with the fingerprint and the backup target; data: <see cref="PageDeleteData"/>.
    /// </summary>
    public const string PageDeleteExecute = "page.delete.execute";

    /// <summary>
    /// The plan of eplan_device_renumber: finds the pages and the devices in scope, never writes; which tags EPLAN gives is
    /// known only after running. Arguments: <see cref="DeviceRenumberArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string DeviceRenumberPlan = "device.renumber.plan";

    /// <summary>
    /// Backs the project up, then lets EPLAN number the device tags in scope in one transaction and reads back (ADR-0013).
    /// Arguments: <see cref="DeviceRenumberArgs"/> with the fingerprint and the backup target; data: <see cref="DeviceRenumberData"/>.
    /// </summary>
    public const string DeviceRenumberExecute = "device.renumber.execute";

    /// <summary>
    /// The plan of eplan_page_renumber: finds the pages by their exact names, never writes; the new names are known only
    /// after running. Arguments: <see cref="PageRenumberArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string PageRenumberPlan = "page.renumber.plan";

    /// <summary>
    /// Backs the project up, then lets EPLAN renumber the pages per structure in one transaction and reads back
    /// (ADR-0013). Arguments: <see cref="PageRenumberArgs"/> with the fingerprint and the backup target; data:
    /// <see cref="PageRenumberData"/>.
    /// </summary>
    public const string PageRenumberExecute = "page.renumber.execute";

    /// <summary>
    /// The plan of eplan_project_update: reads the title block properties and lists what would change, never writes.
    /// Arguments: <see cref="ProjectUpdateArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string ProjectUpdatePlan = "project.update.plan";

    /// <summary>
    /// Sets title block properties and reads them back (ADR-0052). Arguments: <see cref="ProjectUpdateArgs"/> with the
    /// fingerprint; data: <see cref="ProjectUpdateData"/>.
    /// </summary>
    public const string ProjectUpdateExecute = "project.update.execute";

    /// <summary>The structure identifiers of a project, filtered and sliced in the Bridge. Arguments: <see cref="StructureListArgs"/>; data: a list of <see cref="StructureIdentifier"/>.</summary>
    public const string StructureList = "structure.list";

    /// <summary>
    /// What eplan_structure_update would create and describe. Reads only.
    /// Arguments: <see cref="StructureUpdateArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string StructureUpdatePlan = "structure.update.plan";

    /// <summary>
    /// Creates and describes structure identifiers and reads them back. Arguments: <see cref="StructureUpdateArgs"/> with the
    /// fingerprint; data: <see cref="StructureUpdateData"/>.
    /// </summary>
    public const string StructureUpdateExecute = "structure.update.execute";

    /// <summary>
    /// What eplan_structure_delete would remove. Reads only.
    /// Arguments: <see cref="StructureDeleteArgs"/>; data: <see cref="WritePlan"/>.
    /// </summary>
    public const string StructureDeletePlan = "structure.delete.plan";

    /// <summary>
    /// Backs the project up and removes unused structure identifiers. Arguments: <see cref="StructureDeleteArgs"/> with the
    /// fingerprint and backup target; data: <see cref="StructureDeleteData"/>.
    /// </summary>
    public const string StructureDeleteExecute = "structure.delete.execute";

    /// <summary>What eplan_project_open would open. Reads only. Arguments: <see cref="ProjectOpenArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string ProjectOpenPlan = "project.open.plan";

    /// <summary>Opens a project without a dialog. Arguments: <see cref="ProjectOpenArgs"/> with the fingerprint; data: <see cref="ProjectSessionData"/>.</summary>
    public const string ProjectOpenExecute = "project.open.execute";

    /// <summary>What eplan_project_close would close. Reads only. Arguments: <see cref="ProjectCloseArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string ProjectClosePlan = "project.close.plan";

    /// <summary>Closes a project. Arguments: <see cref="ProjectCloseArgs"/> with the fingerprint; data: <see cref="ProjectSessionData"/>.</summary>
    public const string ProjectCloseExecute = "project.close.execute";

    /// <summary>What eplan_project_rename would rename. Reads only. Arguments: <see cref="ProjectRenameArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string ProjectRenamePlan = "project.rename.plan";

    /// <summary>
    /// Backs the project up, copies it under the new name, closes it, opens the copy and removes the old files. Arguments:
    /// <see cref="ProjectRenameArgs"/> with the fingerprint and backup target; data: <see cref="ProjectRenameData"/>.
    /// </summary>
    public const string ProjectRenameExecute = "project.rename.execute";

    /// <summary>What eplan_structure_rename would rename. Reads only. Arguments: <see cref="StructureRenameArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string StructureRenamePlan = "structure.rename.plan";

    /// <summary>
    /// Backs the project up and renames structure identifiers, with everything that uses them. Arguments:
    /// <see cref="StructureRenameArgs"/> with the fingerprint and backup target; data: <see cref="StructureRenameData"/>.
    /// </summary>
    public const string StructureRenameExecute = "structure.rename.execute";

    /// <summary>What eplan_plc_readdress would address. Reads only. Arguments: <see cref="PlcReaddressArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string PlcReaddressPlan = "plc.readdress.plan";

    /// <summary>
    /// Backs the project up, lets EPLAN address its PLC connection points and reads back what changed. Arguments:
    /// <see cref="PlcReaddressArgs"/> with the fingerprint and backup target; data: <see cref="PlcReaddressData"/>.
    /// </summary>
    public const string PlcReaddressExecute = "plc.readdress.execute";

    /// <summary>What eplan_cable_reassign would reach. Reads only. Arguments: <see cref="CableReassignArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string CableReassignPlan = "cable.reassign.plan";

    /// <summary>What eplan_masterdata_update would reach. Reads only. Arguments: <see cref="MasterDataUpdateArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string MasterDataUpdatePlan = "masterdata.update.plan";

    /// <summary>
    /// Backs the project up and replaces its stored master data with the system's, outside a transaction. Arguments:
    /// <see cref="MasterDataUpdateArgs"/> with the fingerprint and backup target; data: <see cref="MasterDataUpdateData"/>.
    /// </summary>
    public const string MasterDataUpdateExecute = "masterdata.update.execute";

    /// <summary>The shield eplan_shield_create would draw. Reads only. Arguments: <see cref="ShieldCreateArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string ShieldCreatePlan = "shield.create.plan";

    /// <summary>Draws the shield and generates the page's connections in one transaction. Arguments: <see cref="ShieldCreateArgs"/> with the fingerprint; data: <see cref="ShieldCreateData"/>.</summary>
    public const string ShieldCreateExecute = "shield.create.execute";

    /// <summary>The pages eplan_plc_generate would create. Reads only. Arguments: <see cref="PlcGenerateArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string PlcGeneratePlan = "plc.generate.plan";

    /// <summary>Generates the PLC schematic pages in one transaction. Arguments: <see cref="PlcGenerateArgs"/> with the fingerprint; data: <see cref="PlcGenerateData"/>.</summary>
    public const string PlcGenerateExecute = "plc.generate.execute";

    /// <summary>
    /// Backs the project up, lets EPLAN assign cable connections to core templates and reads back what changed. Arguments:
    /// <see cref="CableReassignArgs"/> with the fingerprint and backup target; data: <see cref="CableReassignData"/>.
    /// </summary>
    public const string CableReassignExecute = "cable.reassign.execute";

    /// <summary>What eplan_report_configure would change. Reads only. Arguments: <see cref="ReportSettingsArgs"/>; data: <see cref="WritePlan"/>.</summary>
    public const string ReportSettingsPlan = "report.settings.plan";

    /// <summary>Sets report settings and reads them back. Arguments: <see cref="ReportSettingsArgs"/> with the fingerprint; data: <see cref="ReportSettingsData"/>.</summary>
    public const string ReportSettingsExecute = "report.settings.execute";

    /// <summary>
    /// The plan of eplan_language_set: reads the project's language settings and works out the new ones, never writes.
    /// Arguments: <see cref="LanguageSetArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string LanguageSetPlan = "language.set.plan";

    /// <summary>
    /// Adds translation languages and sets the displayed languages, then reads them back; on any failure writes the old
    /// settings back, which a rollback does not (api-notes A28). Arguments: <see cref="LanguageSetArgs"/> with the
    /// fingerprint; data: <see cref="LanguageSetData"/>.
    /// </summary>
    public const string LanguageSetExecute = "language.set.execute";

    /// <summary>
    /// The plan of eplan_language_remove: checks the languages against the project's settings and counts the texts with
    /// translations in them, never writes. Arguments: <see cref="LanguageRemoveArgs"/>; data: <see cref="WritePlan"/>
    /// with details.
    /// </summary>
    public const string LanguageRemovePlan = "language.remove.plan";

    /// <summary>
    /// Backs the project up, then removes the languages with their translations in one transaction and reads the settings
    /// back; on any failure writes the old settings back after the rollback (ADR-0013, api-notes A28). Arguments:
    /// <see cref="LanguageRemoveArgs"/> with the fingerprint and the backup target; data: <see cref="LanguageRemoveData"/>.
    /// </summary>
    public const string LanguageRemoveExecute = "language.remove.execute";

    /// <summary>
    /// The plan of eplan_project_translate: checks the source and translation languages and counts the texts in the
    /// scope that miss a translation language, never writes; what EPLAN fills in is known only after running. Arguments:
    /// <see cref="ProjectTranslateArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string ProjectTranslatePlan = "project.translate.plan";

    /// <summary>
    /// Backs the project up, then lets EPLAN translate the scope with the translation database in one transaction and
    /// reads the texts back (ADR-0013). Arguments: <see cref="ProjectTranslateArgs"/> with the fingerprint and the backup
    /// target; data: <see cref="ProjectTranslateData"/>.
    /// </summary>
    public const string ProjectTranslateExecute = "project.translate.execute";

    /// <summary>
    /// The plan of eplan_terminal_renumber: checks the scheme and finds the strips and the terminals in scope, never
    /// writes; the new names are known only after running. Arguments: <see cref="TerminalRenumberArgs"/>; data:
    /// <see cref="WritePlan"/> with details.
    /// </summary>
    public const string TerminalRenumberPlan = "terminal.renumber.plan";

    /// <summary>
    /// Backs the project up, then lets EPLAN number the terminals in scope in one transaction and reads back (ADR-0013).
    /// Arguments: <see cref="TerminalRenumberArgs"/> with the fingerprint and the backup target; data: <see cref="TerminalRenumberData"/>.
    /// </summary>
    public const string TerminalRenumberExecute = "terminal.renumber.execute";

    /// <summary>
    /// The plan of eplan_cable_renumber: checks the scheme and finds the cables in scope, never writes; the new tags are
    /// known only after running. Arguments: <see cref="CableRenumberArgs"/>; data: <see cref="WritePlan"/> with details.
    /// </summary>
    public const string CableRenumberPlan = "cable.renumber.plan";

    /// <summary>
    /// Backs the project up, then lets EPLAN number the cables in scope in one transaction and reads back (ADR-0013).
    /// Arguments: <see cref="CableRenumberArgs"/> with the fingerprint and the backup target; data: <see cref="CableRenumberData"/>.
    /// </summary>
    public const string CableRenumberExecute = "cable.renumber.execute";

    /// <summary>Plans automatic cable generation. Arguments: CableGenerateArgs; data: WritePlan.</summary>
    public const string CableGeneratePlan = "cable.generate.plan";

    /// <summary>Backs up, generates and guards cable readback. Arguments: CableGenerateArgs; data: CableGenerateData.</summary>
    public const string CableGenerateExecute = "cable.generate.execute";

    /// <summary>
    /// The plan of eplan_connection_number: checks the scheme and counts the project's connections and wire numbers, never
    /// writes; the new wire numbers are known only after running. Arguments: <see cref="ConnectionNumberArgs"/>; data:
    /// <see cref="WritePlan"/> with details.
    /// </summary>
    public const string ConnectionNumberPlan = "connection.number.plan";

    /// <summary>
    /// Backs the project up, then lets EPLAN number the project's connections in one transaction and reads back
    /// (ADR-0013). Arguments: <see cref="ConnectionNumberArgs"/> with the fingerprint and the backup target; data:
    /// <see cref="ConnectionNumberData"/>.
    /// </summary>
    public const string ConnectionNumberExecute = "connection.number.execute";

    /// <summary>
    /// Backs the configured master-data database up with EPLAN's <c>backup /TYPE:MASTERDATA</c> into the Host's new,
    /// empty folder, before a master-data write runs (ADR-0019); changes no database. Arguments:
    /// <see cref="MasterDataBackupArgs"/>; data: <see cref="MasterDataBackupData"/>.
    /// </summary>
    public const string MasterDataBackup = "masterdata.backup";

    /// <summary>
    /// The plan of eplan_part_import: reads the parts XML file the Host resolved below its import root and classifies its
    /// part numbers against the configured parts database, never writes. Arguments: <see cref="PartImportArgs"/>; data:
    /// <see cref="WritePlan"/> with the master data and details, and no project.
    /// </summary>
    public const string PartImportPlan = "part.import.plan";

    /// <summary>
    /// Imports the file into the configured parts database, outside any transaction (S24 r11), and reads it back. A
    /// failure once the import began is OUTCOME_UNKNOWN: nothing rolls an import back. Arguments:
    /// <see cref="PartImportArgs"/> with the fingerprint; data: <see cref="PartImportData"/>.
    /// </summary>
    public const string PartImportExecute = "part.import.execute";

    /// <summary>
    /// The plan of eplan_part_sync: reads the parts the project stores and references and classifies them against the
    /// configured parts database, never writes. Arguments: <see cref="PartSyncArgs"/>; data: <see cref="WritePlan"/>
    /// with the project, the master data and details.
    /// </summary>
    public const string PartSyncPlan = "part.sync.plan";

    /// <summary>
    /// Backs the project up, then lets EPLAN synchronize the project's parts into the configured parts database in one
    /// project transaction, and reads both back (S24 r15: the project stores the parts it referenced, too). The rollback
    /// takes back only the project; a failure once the synchronization began is OUTCOME_UNKNOWN. Arguments:
    /// <see cref="PartSyncArgs"/> with the fingerprint and the backup target; data: <see cref="PartSyncData"/>.
    /// </summary>
    public const string PartSyncExecute = "part.sync.execute";

    /// <summary>
    /// One chunk of a project's canonical snapshot: its pages in ascending order of their numbers, each with its
    /// registered properties, functions and connections, normalised and hashed (docs/design/2026-10-21-m6-bridge-snapshot.md,
    /// 4.1). Reads only. Arguments: <see cref="ProjectSnapshotArgs"/>; data: <see cref="ProjectSnapshotData"/>.
    /// </summary>
    public const string ProjectSnapshot = "project.snapshot";

    /// <summary>
    /// Finds the objects of a list of locators by type number and <c>ObjectIdentifier</c> and checks each against its
    /// name, page, category and position: resolved with its content hash, or stale with the reason, never guessed
    /// (docs/design/2026-10-21-m6-bridge-snapshot.md, 4.6). Reads only. Arguments: <see cref="ObjectResolveArgs"/>;
    /// data: <see cref="ObjectResolveData"/>.
    /// </summary>
    public const string ObjectResolve = "object.resolve";

    /// <summary>Complete function membership for plan impact closure. Arguments: <see cref="PlanFunctionsArgs"/>; data: <see cref="PlanFunctionsData"/>.</summary>
    public const string PlanFunctions = "plan.functions";

    /// <summary>Complete occupied names. Arguments: <see cref="PlanNamesArgs"/>; data: <see cref="PlanNamesData"/>.</summary>
    public const string PlanNames = "plan.names";

    /// <summary>
    /// A project file's database version and compatibility, read without opening or upgrading the project (api-notes
    /// A31). Reads only. Arguments: <see cref="ProjectCompatibilityArgs"/>; data: <see cref="ProjectCompatibilityData"/>.
    /// </summary>
    public const string ProjectCompatibility = "project.compatibility";

    /// <summary>
    /// The plan of a new project from a basic project (.zw9): checks the file and that the destination folder is absent or
    /// empty, never writes (docs/design/2026-10-21-m6-bridge-snapshot.md, 4.8). Arguments: <see cref="NewProjectArgs"/>;
    /// data: <see cref="WritePlan"/> with one <c>create</c> change.
    /// </summary>
    public const string ProjectCreatePlan = "project.create.plan";

    /// <summary>
    /// Creates the project with <c>ProjectManager.CreateProject</c> (api-notes A31, A34) in the empty folder and reads its
    /// page count and <c>PROJ_GUID</c>; on failure deletes what it made. Arguments: <see cref="NewProjectArgs"/> with the
    /// fingerprint; data: <see cref="NewProjectData"/>.
    /// </summary>
    public const string ProjectCreateExecute = "project.create.execute";

    /// <summary>
    /// The plan of restoring a project backup (.zw1) as a new project: checks the file and that the destination folder is
    /// absent or empty, because EPLAN overwrites a project it restores onto (api-notes A31); never writes. Arguments:
    /// <see cref="NewProjectArgs"/>; data: <see cref="WritePlan"/> with one <c>create</c> change.
    /// </summary>
    public const string ProjectRestorePlan = "project.restore.plan";

    /// <summary>
    /// Restores the backup with EPLAN's <c>restore</c> action into the empty folder, which it looks at again right before,
    /// and reads the new project's database version without opening it; on failure deletes what it made. Arguments:
    /// <see cref="NewProjectArgs"/> with the fingerprint; data: <see cref="NewProjectData"/>.
    /// </summary>
    public const string ProjectRestoreExecute = "project.restore.execute";

    /// <summary>
    /// What the Bridge recorded for a write's request ID (ADR-0010). Answered on the pipe thread, never dispatched to
    /// EPLAN's main thread, so it works while a write is running. Arguments: <see cref="OutcomeGetArgs"/>; data:
    /// <see cref="OutcomeGetData"/>.
    /// </summary>
    public const string OutcomeGet = "outcome.get";

    /// <summary>
    /// Asks the Bridge to stop a queued or running invoke, by its request ID (M4 design 4.3). Sent on another connection,
    /// because the invoke's own connection reads nothing until it answers, and answered on the pipe thread like
    /// <see cref="OutcomeGet"/>. The invoke stops at its next safe point and never in the middle of an EPLAN call; a
    /// write that has committed stays committed, and outcome.get tells what became of it. Arguments:
    /// <see cref="OperationCancelArgs"/>; data: <see cref="OperationCancelData"/>.
    /// </summary>
    public const string OperationCancel = "operation.cancel";

    /// <summary>
    /// Asks the engineer to approve a write in a dialog in EPLAN, modal on the main thread until answered or the
    /// deadline (M3 design 4.3, 4.7); other calls get EPLAN_BUSY meanwhile. Arguments: <see cref="ApprovalAskArgs"/>;
    /// data: <see cref="ApprovalAskData"/>.
    /// </summary>
    public const string ApprovalAsk = "approval.ask";
}
