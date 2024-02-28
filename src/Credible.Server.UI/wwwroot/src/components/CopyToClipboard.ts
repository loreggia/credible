export function copyToClipboard(text: string) {
  navigator.clipboard.writeText(text).catch(function (error) {
    console.log(error);
  });
}
