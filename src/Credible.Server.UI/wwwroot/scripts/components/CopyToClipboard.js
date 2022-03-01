export function copyToClipboard(text) {
    navigator.clipboard.writeText(text)
        .catch(function (error) {
            console.log(error);
        });
}
