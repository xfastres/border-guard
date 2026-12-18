extends SceneTree
## Ship notices for the exact engine build used to export the client.
func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size()!=1:
		printerr("Provide the destination file after --")
		quit(1)
		return
	var f := FileAccess.open(args[0],FileAccess.WRITE)
	if f==null:
		quit(1)
		return
	f.store_line("Border Guard uses Godot Engine. https://godotengine.org/")
	f.store_line(Engine.get_license_text())
	for component in Engine.get_copyright_info():
		f.store_line("\n"+str(component.name))
		for part in component.parts:
			for credit in part.copyright: f.store_line(str(credit))
			f.store_line("License: "+str(part.license))
	var licenses := Engine.get_license_info()
	for key in licenses: f.store_line("\n"+str(key)+"\n"+str(licenses[key]))
	f.flush()
	var status := f.get_error()
	f.close()
	quit(0 if status==OK else 1)

