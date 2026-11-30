// Dashboard CRM (UC-06): vẽ biểu đồ bằng Chart.js (file local ở /lib/chart.js).
// Số liệu do controller tính từ view SQL rồi nhúng vào <script id="dash-data">; file này chỉ VẼ, không tính lại.
(function () {
    var AC = '#2563EB', TL = '#0F766E', AM = '#B45309', GR = '#94A3B8', OK = '#198754', DA = '#DC3545';
    var TEXT = '#64748B', GRID = '#E2E8F0';

    function baoLoi(thongBao) {
        // Không có thư viện hoặc dữ liệu hỏng: báo rõ trong từng khung biểu đồ, không để khung trắng
        document.querySelectorAll('.dash-cv').forEach(function (khung) {
            khung.innerHTML = '<div class="dash-state er" role="alert">' + thongBao + '</div>';
        });
    }

    var thanhPhan = document.getElementById('dash-data');
    if (!thanhPhan) { return; }
    if (typeof Chart === 'undefined') { baoLoi('Không tải được thư viện biểu đồ.'); return; }

    var d;
    try { d = JSON.parse(thanhPhan.textContent); }
    catch (e) { baoLoi('Dữ liệu biểu đồ không đọc được.'); return; }

    Chart.defaults.color = TEXT;
    Chart.defaults.borderColor = GRID;
    Chart.defaults.font.family = 'system-ui, "Segoe UI", Arial, sans-serif';

    // Plugin nhỏ: in con số lên đầu mỗi cột/điểm, để không phải di chuột mới thấy số (không dựa vào màu một mình)
    var nhanSo = {
        id: 'nhanSo',
        afterDatasetsDraw: function (chart, args, tuyChon) {
            var ctx = chart.ctx;
            ctx.save();
            ctx.fillStyle = '#1F2937';
            ctx.font = '12px system-ui, "Segoe UI", Arial, sans-serif';
            ctx.textAlign = 'center';
            ctx.textBaseline = 'bottom';
            chart.data.datasets.forEach(function (bo, i) {
                chart.getDatasetMeta(i).data.forEach(function (diem, j) {
                    var gt = bo.data[j];
                    if (gt === null || gt === undefined) { return; }
                    ctx.fillText(gt + (tuyChon.hauTo || ''), diem.x, diem.y - 4);
                });
            });
            ctx.restore();
        }
    };

    function ve(id, loai, nhan, soLieu, mau, hauTo, tenChuoi) {
        var canvas = document.getElementById(id);
        if (!canvas) { return; }
        new Chart(canvas, {
            type: loai,
            data: {
                labels: nhan,
                datasets: [{
                    label: tenChuoi,
                    data: soLieu,
                    backgroundColor: mau,
                    borderColor: Array.isArray(mau) ? mau : mau,
                    borderWidth: 2,
                    tension: 0.3,
                    fill: false
                }]
            },
            plugins: [nhanSo],
            options: {
                responsive: true,
                maintainAspectRatio: false,
                layout: { padding: { top: 22 } },
                plugins: {
                    legend: { display: false },
                    nhanSo: { hauTo: hauTo },
                    tooltip: { callbacks: { label: function (c) { return c.parsed.y + (hauTo || ''); } } }
                },
                scales: { y: { beginAtZero: true, ticks: { callback: function (v) { return v + (hauTo || ''); } } } }
            }
        });
    }

    // ----- Khách hàng (dữ liệu mẫu IBM) -----
    if (d.tenure.nhan.length) {
        ve('c-tenure', 'bar', d.tenure.nhan, d.tenure.churn, AC, '%', 'Tỷ lệ nhãn churn');
        ve('c-retention', 'line', d.tenure.nhan, d.tenure.retention, TL, '%', 'Retention proxy');
    }
    if (d.phi.nhan.length) { ve('c-phi', 'bar', d.phi.nhan, d.phi.gia, AC, '', 'Mức phí hằng tháng TB'); }

    // ----- Dự báo -----
    if (d.ruiro.nhan.length) { ve('c-ruiro', 'bar', d.ruiro.nhan, d.ruiro.tyle, [OK, AM, DA], '%', 'Tỷ lệ khách'); }

    // ----- Tương tác -----
    ve('c-kenh', 'bar', d.kenh.nhan, d.kenh.tyle, AC, '%', 'Tỷ trọng tương tác');
    ve('c-complaint', 'line', d.thang.nhan, d.thang.complaint, TL, '%', 'Tỷ lệ Complaint');

    // ----- Ticket -----
    ve('c-ticket', 'bar', d.ticket.nhan, d.ticket.tyle, [AC, AM, GR], '%', 'Tỷ trọng ticket');
})();