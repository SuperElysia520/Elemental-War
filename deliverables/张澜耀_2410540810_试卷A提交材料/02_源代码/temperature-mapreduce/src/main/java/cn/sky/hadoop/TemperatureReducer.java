package cn.sky.hadoop;

import org.apache.hadoop.io.LongWritable;
import org.apache.hadoop.io.Text;
import org.apache.hadoop.mapreduce.Reducer;

import java.io.IOException;

/**
 * Aggregates every valid hourly observation belonging to one "month/day".
 *
 * Output order: maximum, minimum, arithmetic mean; all in tenths of °C.
 */
public class TemperatureReducer
        extends Reducer<Text, LongWritable, Text, Temperature> {

    @Override
    protected void reduce(
            Text key,
            Iterable<LongWritable> values,
            Context context) throws IOException, InterruptedException {

        long maxTemperature = Long.MIN_VALUE;
        long minTemperature = Long.MAX_VALUE;
        double totalTemperature = 0.0;
        int count = 0;

        for (LongWritable value : values) {
            long temperature = value.get();
            maxTemperature = Math.max(maxTemperature, temperature);
            minTemperature = Math.min(minTemperature, temperature);
            totalTemperature += temperature;
            count++;
        }

        if (count > 0) {
            Temperature result = new Temperature(
                maxTemperature,
                minTemperature,
                totalTemperature / count
            );
            context.write(key, result);
        }
    }
}
