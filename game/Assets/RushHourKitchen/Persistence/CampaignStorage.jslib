mergeInto(LibraryManager.library, {
  RHK_CampaignRead: function (keyPointer) {
    var response;
    try {
      response = { ok: true, value: window.localStorage.getItem(UTF8ToString(keyPointer)) };
    } catch (error) {
      response = { ok: false, error: String(error.name || 'StorageError') + ': ' + String(error.message || error) };
    }
    var text = JSON.stringify(response);
    var length = lengthBytesUTF8(text) + 1;
    var pointer = _malloc(length);
    stringToUTF8(text, pointer, length);
    return pointer;
  },
  RHK_CampaignWrite: function (keyPointer, valuePointer) {
    var response;
    try {
      window.localStorage.setItem(UTF8ToString(keyPointer), UTF8ToString(valuePointer));
      response = { ok: true };
    } catch (error) {
      response = { ok: false, error: String(error.name || 'StorageError') + ': ' + String(error.message || error) };
    }
    var text = JSON.stringify(response);
    var length = lengthBytesUTF8(text) + 1;
    var pointer = _malloc(length);
    stringToUTF8(text, pointer, length);
    return pointer;
  }
});
