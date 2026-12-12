
(function () {

    const dashboard = document.getElementById("dashboardSection");
    const datasetSelect = document.getElementById("datasetSelect");

    if (!dashboard || !datasetSelect) return;

    const panel = document.createElement("section");

    panel.className = "quality-section";

    panel.innerHTML = `
        <h3>InsightX AI Data Assistant</h3>

        <p class="note">
            Ask questions about your selected dataset in natural language.
        </p>

        <textarea
            id="insightQuestion"
            rows="3"
            maxlength="300"
            placeholder="Example: Which category generated the highest sales?"
            style="width:100%;padding:12px;border:1px solid #d8deea;
                   border-radius:7px;margin-top:15px;resize:vertical;">
        </textarea>

        <div style="display:flex;gap:10px;flex-wrap:wrap;margin-top:12px;">
            <button type="button" id="askInsightButton">
                Ask InsightX
            </button>

            <button type="button" class="secondary" id="clearInsightButton">
                Clear
            </button>
        </div>

        <div style="display:flex;gap:8px;flex-wrap:wrap;margin-top:15px;">
            <button type="button" class="insightSample"
                data-question="Give me a summary of this dataset">
                Dataset Summary
            </button>

            <button type="button" class="insightSample"
                data-question="Which category has the highest sales?">
                Top Category
            </button>

            <button type="button" class="insightSample"
                data-question="Which product generated the highest revenue?">
                Top Product
            </button>

            <button type="button" class="insightSample"
                data-question="What is the average sale?">
                Average Sale
            </button>
        </div>

        <div id="insightResult"
             style="margin-top:20px;padding:18px;background:#f4f6fa;
                    border-radius:9px;"
             hidden>

            <p style="font-size:12px;color:#68758a;">
                ANALYSIS RESULT
            </p>

            <h4 id="insightIntent" style="margin:8px 0;"></h4>

            <p id="insightAnswer" style="line-height:1.7;"></p>

            <h4 style="margin-top:18px;">Supporting Data</h4>

            <pre id="insightEvidence"
                 style="white-space:pre-wrap;overflow-wrap:anywhere;
                        font-size:12px;margin-top:8px;"></pre>
        </div>

        <p id="insightStatus" class="note"></p>
    `;

    const charts = dashboard.querySelector(".charts");

    charts.insertAdjacentElement("afterend", panel);

    const questionInput = document.getElementById("insightQuestion");
    const answerBox = document.getElementById("insightAnswer");
    const resultBox = document.getElementById("insightResult");
    const status = document.getElementById("insightStatus");

    // Sample question buttons

    document.querySelectorAll(".insightSample")
        .forEach(button => {

            button.addEventListener("click", function () {
                questionInput.value = this.dataset.question;
            });
        });

    // Ask the backend

    async function askQuestion() {

        const id = datasetSelect.value;
        const question = questionInput.value.trim();

        if (!id) {
            status.textContent = "Please select a dataset.";
            return;
        }

        if (!question) {
            status.textContent = "Please enter a question.";
            return;
        }

        const button = document.getElementById("askInsightButton");

        button.disabled = true;
        status.textContent = "Analyzing your dataset...";
        resultBox.hidden = true;

        try {

            const response = await fetch(
                `/api/datasets/${id}/ask`,
                {
                    method: "POST",
                    credentials: "include",
                    headers: {
                        "Content-Type": "application/json"
                    },
                    body: JSON.stringify({
                        question: question
                    })
                }
            );

            const text = await response.text();

            let data;

            try {
                data = text ? JSON.parse(text) : {};
            } catch {
                data = { detail: text };
            }

            if (!response.ok) {
                throw new Error(
                    data.detail || data.title ||
                    "Unable to analyze the dataset."
                );
            }

            document.getElementById("insightIntent").textContent =
                data.intent;

            answerBox.textContent = data.answer;

            document.getElementById("insightEvidence").textContent =
                JSON.stringify(data.evidence, null, 2);

            resultBox.hidden = false;

            status.textContent =
                "Analysis completed using the selected dataset.";

        } catch (error) {

            status.textContent = "Error: " + error.message;

        } finally {

            button.disabled = false;
        }
    }

    document.getElementById("askInsightButton")
        .addEventListener("click", askQuestion);

    document.getElementById("clearInsightButton")
        .addEventListener("click", function () {

            questionInput.value = "";
            resultBox.hidden = true;
            status.textContent = "";

        });

})();
