
(function () {

    const cleanButton = document.getElementById("cleanButton");
    const datasetSelect = document.getElementById("datasetSelect");

    if (!cleanButton || !datasetSelect) {
        console.error("InsightX cleaning controls were not found.");
        return;
    }

    const panel = document.createElement("div");

    panel.style.cssText =
        "width:100%;flex-basis:100%;background:#f4f6fa;" +
        "padding:16px;border-radius:8px;display:flex;" +
        "gap:12px;flex-wrap:wrap;align-items:center;";

    panel.innerHTML = `
        <strong style="width:100%">Advanced Cleaning Options</strong>

        <div>
            <label for="missingStrategy">Missing Value Strategy</label>
            <select id="missingStrategy">
                <option value="keep">Keep Missing Values</option>
                <option value="remove-row">Remove Rows With Missing Values</option>
                <option value="fill-value">Fill With Custom Value</option>
                <option value="fill-mean">Fill Numeric Values With Mean</option>
            </select>
        </div>

        <div id="fillValueGroup" hidden>
            <label for="fillValue">Fill Value</label>
            <input id="fillValue" type="text" value="0">
        </div>

        <label>
            <input type="checkbox" id="removeDuplicates" checked>
            Remove Duplicates
        </label>

        <label>
            <input type="checkbox" id="trimWhitespace" checked>
            Trim Whitespace
        </label>

        <button type="button" id="advancedCleanButton">
            Run Advanced Cleaning
        </button>

        <p id="advancedCleanStatus"
           style="width:100%;font-size:13px;"></p>
    `;

    cleanButton.insertAdjacentElement("afterend", panel);

    const strategy = document.getElementById("missingStrategy");
    const fillGroup = document.getElementById("fillValueGroup");
    const advancedButton = document.getElementById("advancedCleanButton");
    const status = document.getElementById("advancedCleanStatus");

    strategy.addEventListener("change", function () {
        fillGroup.hidden = strategy.value !== "fill-value";
    });

    advancedButton.addEventListener("click", async function () {

        const datasetId = datasetSelect.value;

        if (!datasetId) {
            status.textContent = "Please select a dataset.";
            return;
        }

        const requestBody = {
            missingValueStrategy: strategy.value,
            fillValue: document.getElementById("fillValue").value,
            removeDuplicates:
                document.getElementById("removeDuplicates").checked,
            trimWhitespace:
                document.getElementById("trimWhitespace").checked
        };

        advancedButton.disabled = true;
        status.textContent = "Cleaning your dataset...";

        try {

            const response = await fetch(
                `/api/datasets/${datasetId}/clean-advanced`,
                {
                    method: "POST",
                    credentials: "include",
                    headers: {
                        "Content-Type": "application/json"
                    },
                    body: JSON.stringify(requestBody)
                }
            );

            const data = await response.json();

            if (!response.ok) {
                throw new Error(
                    data.detail ||
                    data.title ||
                    "Advanced cleaning failed."
                );
            }

            const newOption = document.createElement("option");

            newOption.value = data.cleanedDatasetId;

            newOption.textContent =
                `${data.cleanedDatasetName} (ID: ${data.cleanedDatasetId})`;

            datasetSelect.add(newOption);

            datasetSelect.value = data.cleanedDatasetId;

            datasetSelect.dispatchEvent(
                new Event("change")
            );

            const result = data.result;

            status.textContent =
                `Cleaning completed. ` +
                `Duplicates removed: ${result.removedDuplicates}; ` +
                `Empty rows removed: ${result.emptyRowsRemoved}; ` +
                `Rows removed for missing data: ${result.rowsRemovedForMissingValues}; ` +
                `Cells filled: ${result.missingCellsFilled}; ` +
                `Missing cells remaining: ${result.missingCellsRemaining}.`;

        } catch (error) {

            status.textContent = "Error: " + error.message;

        } finally {

            advancedButton.disabled = false;
        }
    });

})();
