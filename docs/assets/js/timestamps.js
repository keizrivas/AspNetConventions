// Replaces the timestamp placeholder of the code snippets with the current time (UTC).
// The number of decimals is kept: "0000-00-00T00:00:00.000Z" or "0000-00-00T00:00:00.000000Z".
(function () {
    var PLACEHOLDER = /0000-00-00T00:00:00\.(0+)Z/g;

    function replaceTimestamps() {
        var now = new Date().toISOString();
        var seconds = now.slice(0, 19);
        var milliseconds = now.slice(20, 23);

        // Only the text nodes change, so the highlighting and the copy button keep working
        var walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
        while (walker.nextNode()) {
            var node = walker.currentNode;
            if (node.data.indexOf('0000-00-00T') === -1 || node.parentElement.closest('script, style')) continue;

            node.data = node.data.replace(PLACEHOLDER, function (_, decimals) {
                return seconds + '.' + milliseconds.padEnd(decimals.length, '0').slice(0, decimals.length) + 'Z';
            });
        }
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', replaceTimestamps);
    } else {
        replaceTimestamps();
    }

    // Docmd replaces the content without reloading the page when navigating
    document.addEventListener('docmd:page-mounted', replaceTimestamps);
})();
