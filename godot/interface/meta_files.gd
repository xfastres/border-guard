extends Node

const UI = preload("res://interface/atelier.gd")

var campaign
var rebuild: Callable
var status: Label
var retry: Button
var dialog: FileDialog
var confirmation: ConfirmationDialog
var staged_json := ""
var notice := ""
var run_id := ""

static func attach(scene:Node, parent:Container, model, update:Callable) -> void:
	var files = scene.get_node_or_null("MetaFiles")
	if files == null:
		files = new()
		files.name = "MetaFiles"
		scene.add_child(files)
	files._toolbar(parent,model,update)

func _toolbar(parent:Container, model, update:Callable) -> void:
	if run_id != model.run_id:
		notice=""
		run_id=model.run_id
	campaign=model
	rebuild=update
	var row:=UI.row(12)
	parent.add_child(row)
	status=UI.label("",16,UI.PALE)
	status.text_overrun_behavior=TextServer.OVERRUN_TRIM_ELLIPSIS
	row.add_child(UI.expand(status))
	row.add_child(UI.button("导出传承", _select.bind(true)))
	row.add_child(UI.button("导入传承", _select.bind(false)))
	retry=UI.button("重试保存", _retry)
	row.add_child(retry)
	_status()

func _status() -> void:
	if not is_instance_valid(status): return
	var text:=notice if not notice.is_empty() else "传承碎片　%d" % int(campaign.meta.get("legacyShards",0))
	if not str(campaign.save_error).is_empty(): text+="　"+str(campaign.save_error)
	status.text=text
	status.tooltip_text=text
	retry.visible=not str(campaign.save_error).is_empty()

func _select(exporting:bool) -> void:
	_close_picker()
	dialog=FileDialog.new()
	dialog.use_native_dialog=false
	dialog.access=FileDialog.ACCESS_FILESYSTEM
	dialog.file_mode=FileDialog.FILE_MODE_SAVE_FILE if exporting else FileDialog.FILE_MODE_OPEN_FILE
	dialog.title="导出传承 JSON" if exporting else "导入传承 JSON"
	dialog.filters=PackedStringArray(["*.json ; JSON 存档"])
	dialog.initial_position=Window.WINDOW_INITIAL_POSITION_CENTER_MAIN_WINDOW_SCREEN
	var folder:=OS.get_system_dir(OS.SYSTEM_DIR_DOCUMENTS)
	if DirAccess.dir_exists_absolute(folder): dialog.current_dir=folder
	if exporting: dialog.current_file="边境守卫-传承.json"
	dialog.file_selected.connect(_export_file if exporting else _stage_import)
	dialog.canceled.connect(dialog.queue_free)
	dialog.get_cancel_button().text="取消"
	add_child(dialog)
	dialog.popup_centered_ratio(0.7)

func _close_picker() -> void:
	if is_instance_valid(dialog):
		dialog.hide()
		dialog.queue_free()
		dialog=null

func _export_file(path:String) -> void:
	_close_picker()
	var target:=path if not path.get_extension().is_empty() else path+".json"
	var temp:=target+".%s.tmp"%Time.get_ticks_usec()
	var file:=FileAccess.open(temp,FileAccess.WRITE)
	if file==null:
		notice="无法写入所选目录，请重新选择。"
	else:
		var ok:=file.store_string(campaign.export_meta())
		file.flush()
		ok=ok and file.get_error()==OK
		file.close()
		if ok and DirAccess.rename_absolute(temp,target)==OK:
			notice="已导出 "+target.get_file()
		else:
			DirAccess.remove_absolute(temp)
			notice="导出失败，请检查文件写入权限。"
	_status()

func _stage_import(path:String) -> void:
	_close_picker()
	var file:=FileAccess.open(path,FileAccess.READ)
	if file==null:
		notice="无法读取所选文件。"
		_status()
		return
	var raw:=file.get_as_text()
	file.close()
	var json:=JSON.new()
	if json.parse(raw)!=OK or not json.data is Dictionary:
		notice="文件内容不是有效的传承 JSON。"
		_status()
		return
	staged_json=raw
	if is_instance_valid(confirmation): confirmation.queue_free()
	confirmation=ConfirmationDialog.new()
	confirmation.title="替换当前传承？"
	confirmation.dialog_text="导入「%s」将替换当前传承的碎片、解锁记录和出战配置。"%path.get_file()
	confirmation.ok_button_text="替换并导入"
	confirmation.cancel_button_text="取消"
	confirmation.confirmed.connect(_import_confirmed)
	confirmation.canceled.connect(_cancel_import)
	add_child(confirmation)
	confirmation.popup_centered(Vector2i(510,170))
	confirmation.get_cancel_button().grab_focus()

func _cancel_import() -> void:
	staged_json=""
	if is_instance_valid(confirmation):
		confirmation.hide()
		confirmation.queue_free()
		confirmation=null

func _import_confirmed() -> void:
	var raw:=staged_json
	_cancel_import()
	if raw.is_empty(): return
	if campaign.import_meta(raw):
		notice="已导入传承　·　碎片 %d"%campaign.meta.legacyShards
		rebuild.call()
	else:
		notice="导入失败，请检查存档版本与保存权限。"
		_status()

func _retry() -> void:
	notice="已保存传承" if campaign.retry_save() else "保存失败，可先导出传承备份。"
	_status()
