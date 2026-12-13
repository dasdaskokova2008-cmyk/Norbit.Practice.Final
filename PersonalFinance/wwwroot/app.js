const today = () => {
    const now = new Date();
    return new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
};

async function request(path, method = 'GET', body) {
    const response = await fetch('/api/' + path, {
        method,
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body)
    });
    if (!response.ok) {
        const message = await response.text();
        if (response.headers.get('Content-Type')?.includes('json')) {
            throw new Error('Проверьте значения полей.');
        }
        throw new Error(message || 'Операция недоступна. Обновите список.');
    }
    return response.status === 204 ? null : response.json();
}

Vue.createApp({
    data() {
        return {
            tabs: { transactions: 'Расходы', categories: 'Бюджет на месяц', items: 'Виды расходов', savings: 'Копилка' },
            nouns: { transactions: 'расход', categories: 'раздел бюджета', items: 'вид расхода' },
            addLabels: { transactions: 'Добавить расход', categories: 'Добавить раздел', items: 'Добавить вид расхода' },
            headers: {
                transactions: ['Дата', 'Вид расхода', 'Комментарий', 'Сумма'],
                categories: ['На что', 'Запланировано', 'Потрачено', 'Осталось'],
                items: ['Вид расхода', 'Раздел бюджета', 'Статус']
            },
            periods: { day: 'День', month: 'Месяц', all: 'Всё время' },
            wallet: null, operation: '', draft: {}, preview: null, method: 'proportional', serial: 0, current: today().slice(0,7),
            tab: 'transactions', kind: 'transactions', period: 'month', day: today(),
            categories: [], items: [], transactions: [], form: {},
            error: '', notice: '', formError: '', saving: false, loading: true
        };
    },
    computed: {
        plan() { return this.wallet?.plan; },
        terms() { return this.wallet?.terms; },
        changes() { return this.preview?.lines.filter(x => x.amount !== x.proposed) || []; },
        actionLabel() {
            return {initial:'Бюджет на месяц',income:'Пополнить счёт',terms:this.terms?'Настройки копилки':'Создать копилку',
                deposit:'Перевести в копилку',withdraw:'Снять на счёт',remainder:'Остаток прошлого месяца',rebalance:'Перераспределить бюджет'}[this.operation];
        },
        history() {
            return this.wallet.history.filter(m => this.tab !== 'savings' || ['interest','deposit','withdraw'].includes(m.kind));
        },
        month() { return this.day.slice(0, 7); },
        periodText() { return { day: 'за день', month: 'за месяц', all: 'за всё время' }[this.period]; },
        rows() {
            if (this.tab === 'categories') return this.categories.map(c => ({...c,budget:this.plan?.limits[c.id] ?? c.budget}));
            if (this.tab !== 'transactions') return this[this.tab] || [];
            if (this.period === 'all') return this.transactions;
            const prefix = this.period === 'day' ? this.day : this.month;
            return this.transactions.filter(t => t.date.startsWith(prefix));
        },
        total() { return this.rows.reduce((sum, t) => sum + Math.round(t.amount * 100), 0) / 100; },
        sticker() {
            if (this.total < 500) return { color: 'green', text: 'Экономный день' };
            if (this.total <= 2000) return { color: 'yellow', text: 'Обычные траты' };
            return { color: 'red', text: 'Затратный день' };
        },
        byCategory() {
            const sums = {};
            for (const t of this.transactions) {
                if (!t.date.startsWith(this.month)) continue;
                const id = this.item(t.itemId)?.categoryId;
                sums[id] = ((Math.round((sums[id] || 0) * 100)) + Math.round(t.amount * 100)) / 100;
            }
            return sums;
        },
        budget() { return this.plan?.funds ?? 0; },
        spent() { return Math.round((this.budget - (this.plan?.cash ?? 0))*100)/100; },
        progress() { return this.budget ? Math.min(100, this.spent / this.budget * 100) : this.spent ? 100 : 0; },
        locked() { return this.form.id && this.item(this.form.itemId)?.isActive === false; },
        selectable() { return this.items.filter(i => i.isActive || (this.locked && this.form.itemId === i.id)); }
    },
    methods: {
        movementName(m) {
            return {initial:'Бюджет на месяц',income:'Пополнение счёта',deposit:'В копилку',withdraw:'Из копилки',
                interest:m.amount<0?'Уточнение процентов':'Проценты'}[m.kind];
        },
        parseAmount(value) {
            const text = String(value ?? '').trim().replace(',', '.');
            if (!/^\d{1,12}([.]\d{1,2})?$/.test(text)) throw new Error('Введите сумму с точностью до копейки.');
            return Number(text);
        },
        async openMoney(action) {
            this.operation = action;
            this.formError = this.notice = '';
            this.draft = { amount: action==='initial'? this.plan.initial ?? '' : action==='remainder'? this.wallet.offer : '', note:'',
                rate:this.terms?.rate ?? '', frequency:this.terms?.frequency ?? 'monthly', basis:this.terms?.basis ?? 'daily' };
            this.preview = null;
            this.$refs.moneyDialog.showModal();
            if (action === 'rebalance') await this.calculate();
        },
        async calculate() {
            const method = this.method;
            this.preview = null;
            this.formError = '';
            try {
                const plan = await request('wallet/preview?month='+this.month+'-01&method='+method);
                if (method === this.method) this.preview = plan;
            } catch(e) { this.formError = e.message; }
        },
        async submitMoney(decline = false) {
            if (this.saving) return;
            this.saving = true;
            const action = this.operation;
            try {
                const month = this.month+'-01';
                const d = this.draft;
                if (action==='terms') {
                    await request('savings/terms','PUT',{rate:this.parseAmount(d.rate),basis:d.basis,frequency:d.frequency});
                } else if (action==='rebalance') {
                    await request('wallet/rebalance','POST',{month,method:this.method,lines:this.preview.lines});
                } else {
                    const amount = decline ? 0 : this.parseAmount(d.amount);
                    if (!decline && !amount && action!=='initial') throw new Error('Сумма должна быть больше нуля.');
                    if (action==='initial') await request('wallet/months/'+month,'PUT',{amount});
                    else if (action==='income') await request('wallet/income','POST',{amount,note:d.note});
                    else if (action==='remainder') await request('savings/remainder','POST',{amount});
                    else await request('savings/transfers','POST',{amount,direction:action});
                }
                this.$refs.moneyDialog.close();
                this.notice = decline ? 'Остаток оставлен на счёте.' : 'Сохранено';
                await this.load();
            } catch(e) { if(decline) this.error=e.message; else this.formError=e.message; }
            finally { this.saving = false; }
        },
        money(value) { return value.toLocaleString('ru-RU', { style: 'currency', currency: 'RUB' }); },
        pretty(date) { return date.split('-').reverse().join('.'); },
        category(id) { return this.categories.find(c => c.id === id); },
        item(id) { return this.items.find(i => i.id === id); },
        setDay(value) { if (value) this.day = value; },
        setMonth(value) { if (value) this.day = value + '-01'; },
        shift(step) {
            const date = new Date(this.day + 'T00:00:00Z');
            if (this.tab === 'transactions' && this.period === 'day') date.setUTCDate(date.getUTCDate() + step);
            else date.setUTCMonth(date.getUTCMonth() + step, 1);
            if (date.getUTCFullYear() > 0 && date.getUTCFullYear() < 10000) this.day = date.toISOString().slice(0, 10);
        },
        async load() {
            const serial = ++this.serial;
            this.current = today().slice(0,7);
            this.loading = true;
            this.error = '';
            try {
                const data = await Promise.all(['categories','items','transactions','wallet?month='+this.month+'-01'].map(path => request(path)));
                if (serial === this.serial) [this.categories,this.items,this.transactions,this.wallet] = data;
            } catch (e) { if (serial===this.serial) this.error = e.message; }
            finally { if (serial===this.serial) this.loading = false; }
        },
        openForm(kind, record) {
            this.notice = '';
            if (!record && kind === 'transactions' && !this.items.some(i => i.isActive)) {
                this.tab = 'items';
                this.notice = 'Сначала добавьте или включите вид расхода.';
                return;
            }
            if (kind === 'items' && !this.categories.length) {
                this.tab = 'categories';
                this.notice = 'Сначала создайте раздел бюджета.';
                return;
            }
            this.kind = kind;
            this.formError = '';
            const date = this.period === 'all' || (this.period === 'month' && this.month === today().slice(0, 7))
                ? today() : this.day;
            const defaults = {
                categories: { name: '', budget: '', isActive: true },
                items: { name: '', categoryId: '', isActive: true },
                transactions: { date, amount: '', comment: '', itemId: '' }
            };
            this.form = record ? { ...record } : defaults[kind];
            this.$nextTick(() => this.$refs.dialog.showModal());
        },
        async save() {
            if (this.saving) return;
            this.saving = true;
            try {
                const { id, ...body } = this.form;
                for (const key of ['amount', 'budget']) {
                    if (!(key in body)) continue;
                    body[key] = this.parseAmount(body[key]);
                }
                const query = this.kind === 'categories' ? '?month='+this.month+'-01' : '';
                await request(this.kind + (id ? '/' + id : '') + query, id ? 'PUT' : 'POST', body);
                if (this.kind === 'transactions') this.day = body.date;
                this.$refs.dialog.close();
                this.notice = 'Сохранено';
                await this.load();
            } catch (e) { this.formError = e.message; }
            finally { this.saving = false; }
        },
        async remove(row) {
            const description = row.name || this.item(row.itemId)?.name + ' · ' + this.money(row.amount);
            if (!confirm('Удалить «' + description + '»?')) return;
            try {
                await request(this.tab + '/' + row.id, 'DELETE');
                this.notice = 'Удалено';
                await this.load();
            } catch (e) { this.error = e.message; }
        }
    },
    watch: {
        month() { this.load(); },
        tab() { this.notice = ''; if(this.tab==='savings') this.day=today(); }
    },
    mounted() {
        this.load();
        this.dateChecked = today();
        this.timer = setInterval(() => {
            if(this.dateChecked !== today()) {
                this.dateChecked = today();
                if (this.current !== today().slice(0,7) && this.month === this.current) this.day = today();
                this.load();
            }
        },60000);
    },
    beforeUnmount() { clearInterval(this.timer); }
}).mount('#app');
