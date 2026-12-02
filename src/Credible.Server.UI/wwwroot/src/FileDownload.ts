/**
 * Saves a file that was downloaded (and opened) by the app.
 * @param fileName The file name.
 * @param contentType The content type.
 * @param content The file's bytes.
 */
export function saveFile(fileName: string, contentType: string, content: Uint8Array<ArrayBuffer>) {
  const url = URL.createObjectURL(new Blob([content], { type: contentType }));
  const anchorElement = document.createElement("a");
  anchorElement.href = url;
  anchorElement.download = fileName;
  anchorElement.click();
  anchorElement.remove();
  // after the browser has started the download
  setTimeout(() => URL.revokeObjectURL(url), 10_000);
}
