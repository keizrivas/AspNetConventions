import Alpine from 'alpinejs'
import PackageMetadata from './package_metadata.js'
import Appearance from './appearance.js'
import JsonViewer from './json_viewer.js'
import './typed_animation.js'
import './glowing_animation.js'
import './scroll_reveal.js'
import './diff_scrubber.js'
import { 
    createIcons, 
    Terminal,
    Menu,
    Check,
    Copy,
    Star,
    GitFork,
    Download,
    Layers,
    Package,
    ArrowRight,
    BookOpenText,
    Sun,
    Moon,
    X,
    ChevronDown,
    CornerDownRight,
    Plus,
    Minus,
    ShieldAlert,
    Bug,
    Info,
    SquareArrowOutUpRight,
    Link,
    Route,
    Braces,
    FileJson,
} from 'lucide';

(function() {

    // Setup number formatter for compact display
    window.Formatter = new Intl.NumberFormat("en-US", {
        notation: "compact",
        compactDisplay: "short"
    });

    // Setup Alpine.js
    window.Alpine = Alpine

    // Register the packageMetadata component
    Alpine.store('packageMetadata', PackageMetadata);

    // Page dark/light appearance
    Alpine.store('Appearance', Appearance);

    // Register the jsonViewer component
    Alpine.data('jsonViewer', JsonViewer);

    // Register the jsonResponse component
    // Values are kept deliberately short so no line clips horizontally
    // inside the response mock at any breakpoint.
    var json = `{"status":"success","statusCode":201,"message":"Transaction created.","data":{"transactionId":"BNK_5290","amount":250.38,"currency":"USD","fromAccount":"****4582","toAccount":"****9174","status":"pending","createdAt":"[DATE]"},"metadata":{"requestType":"POST","timestamp":"[DATE]","traceId":"00-ed89d1cc-99b8b9a3-00","path":"/api/transactions"}}`;
    var currentDate = new Date().toISOString().slice(0, 19) + "Z";
    json = json.replace(/\[DATE\]/g, currentDate);
    Alpine.store('jsonResponse', json);

    // Short envelope used by the quickstart section
    var quickstartJson = `{"status":"success","statusCode":200,"data":{"id":42,"userName":"ada"},"metadata":{"requestType":"GET","timestamp":"[DATE]","path":"/users/42"}}`;
    quickstartJson = quickstartJson.replace(/\[DATE\]/g, currentDate);
    Alpine.store('jsonQuickstart', quickstartJson);

    // Start Alpine.js after DOM is ready
    Alpine.start();

    // Built Lucide icons 
    createIcons({
        icons: {
            Terminal,
            Menu,
            Check,
            Copy,
            Star,
            GitFork,
            Download,
            Layers,
            Package,
            ArrowRight,
            BookOpenText,
            Sun,
            Moon,
            X,
            ChevronDown,
            CornerDownRight,
            Plus,
            Minus,
            ShieldAlert,
            Bug,
            Info,
            SquareArrowOutUpRight,
            Link,
            Route,
            Braces,
            FileJson,
        }
    });

})();

